/// The touchpad's brain: turns raw pointer events into mouse actions, ignoring touches that are probably not meant.
/// Plain Dart (no widgets), so every rule is tested with simulated pointers.
library;

import 'dart:async';
import 'dart:math' as math;
import 'dart:ui' show Offset;

import 'control_channel.dart' show KeySink, PadSink;
import 'haptics.dart';

/// Rules against accidental touches. Each can be switched off in the settings.
class TouchGuard {
  const TouchGuard({
    this.palm = true,
    this.edge = true,
    this.screenWidth = 0,
    this.edgeMargin = 24,
    this.palmRadius = 24,
    this.lateFingerAfter = const Duration(milliseconds: 150),
  });

  final bool palm, edge;
  final double screenWidth, edgeMargin;

  /// A contact wider than this (logical pixels, along its long side) is a palm or a thumb lying flat, not a fingertip.
  final double palmRadius;

  /// A second finger that lands this long after the first, while the first is already moving the pointer, is a stray touch.
  final Duration lateFingerAfter;

  /// Touches that start at the very edge are a gripping hand or Android's back gesture.
  bool inEdge(double x) => edge && screenWidth > 0 && (x < edgeMargin || x > screenWidth - edgeMargin);

  bool isPalm(double radiusMajor) => palm && radiusMajor > palmRadius;

  bool isLateFinger(Duration sinceFirstDown, bool firstMoved) => palm && firstMoved && sinceFirstDown > lateFingerAfter;

  TouchGuard copyWith({bool? palm, bool? edge, double? screenWidth}) =>
      TouchGuard(palm: palm ?? this.palm, edge: edge ?? this.edge, screenWidth: screenWidth ?? this.screenWidth, edgeMargin: edgeMargin, palmRadius: palmRadius, lateFingerAfter: lateFingerAfter);
}

/// How much faster swipes go further. The number is the extra gain at a fast flick: Medium doubles the pointer's speed.
enum Acceleration {
  off(0, 'Off'),
  low(0.5, 'Low'),
  medium(1, 'Medium'),
  high(2, 'High');

  const Acceleration(this.extra, this.label);
  final double extra;
  final String label;
}

class PadSettings {
  const PadSettings({this.speed = 1.5, this.tapToClick = true, this.naturalScroll = true, this.acceleration = Acceleration.medium, this.scrollSpeed = 1.0});

  /// Pointer speed, 0.5 to 3.
  final double speed;

  /// How far a page scrolls for the same finger movement, 0.5 (slower) to 3 (faster).
  final double scrollSpeed;
  final bool tapToClick, naturalScroll;
  final Acceleration acceleration;
}

class _Pointer {
  _Pointer(this.start, this.down, {required this.rejected})
      : last = start,
        lastTime = down;
  final Offset start;
  final Duration down;
  Offset last;
  Duration lastTime;
  bool moved = false;
  final bool rejected;
}

class PadController {
  PadController({required this.sink, required this.haptics, this.guard = const TouchGuard(), this.settings = const PadSettings()});

  final PadSink sink;
  final Haptics haptics;
  TouchGuard guard;
  PadSettings settings;

  /// A tap is shorter than this and moves less than [deadZone].
  static const tapTime = Duration(milliseconds: 250);

  /// Touch and move within this long of a tap to drag.
  static const dragWindow = Duration(milliseconds: 300);

  /// The finger must travel this far before the pointer moves, so a resting finger does not drift.
  static const deadZone = 6.0;

  /// Finger travel that makes one scroll tick and one soft tick while the pointer moves: the user's Tick spacing.
  double get tickEvery => haptics.settings.spacing.scrollDistance;
  double get moveTickEvery => haptics.settings.spacing.moveDistance;

  /// Scroll units per pixel of two-finger movement (120 units is one notch).
  static const scrollUnitsPerPixel = 4.0;

  final _pointers = <int, _Pointer>{};
  bool _locked = false;
  Duration? _lastTapUp;
  Duration? _firstDown;
  bool _dragPending = false, _dragging = false, _twoFinger = false, _twoMoved = false, _ignoreRest = false;
  double _rx = 0, _ry = 0, _sx = 0, _sy = 0, _tick = 0, _moveTick = 0;
  final _speeds = <double>[];   // the last few finger speeds (dp per second), so acceleration is smooth

  bool get locked => _locked;
  bool get dragging => _dragging;

  Iterable<_Pointer> get _active => _pointers.values.where((p) => !p.rejected);

  /// While locked every touch is ignored; locking lets go of a drag in progress.
  set locked(bool value) {
    _locked = value;
    if (value) releaseAll();
  }

  void down(int id, Offset global, Duration time, {double radius = 0}) {
    if (_locked) return;
    final rejected = guard.inEdge(global.dx) || guard.isPalm(radius);
    var reject = rejected;
    final active = _active.toList();
    if (!reject) {
      if (active.isEmpty) {
        _firstDown = time;
        _twoFinger = _twoMoved = _ignoreRest = false;
        _dragPending = _lastTapUp != null && time - _lastTapUp! < dragWindow;
        _rx = _ry = _sx = _sy = _tick = _moveTick = 0;
        _speeds.clear();
        haptics.fire(HapticKind.touch);   // the pad answers a finger landing, before it does anything
      } else if (active.length >= 2 || _dragging || guard.isLateFinger(time - (_firstDown ?? time), active.first.moved)) {
        reject = true;   // a third finger, a finger during a drag, or a stray one
      } else {
        _twoFinger = true;
        _dragPending = false;
      }
    }
    _pointers[id] = _Pointer(global, time, rejected: reject);
  }

  void move(int id, Offset global, Duration time) {
    final p = _pointers[id];
    if (_locked || p == null || p.rejected) return;
    final delta = global - p.last;
    final elapsed = time - p.lastTime;
    p.last = global;
    p.lastTime = time;
    if (_ignoreRest) return;
    final active = _active.toList();

    if (!p.moved) {
      if ((global - p.start).distance < deadZone) return;
      p.moved = true;
      if (active.length == 1 && _dragPending && !_dragging) {
        _dragging = true;
        sink.button('l', true);
        haptics.fire(HapticKind.drag);
      }
      return;   // the distance already covered while inside the dead zone is not sent
    }

    if (_twoFinger && active.length >= 2) {
      _twoMoved = true;
      _scroll(delta / 2);
    } else if (active.length == 1) {
      _movePointer(delta, elapsed);
    }
  }

  void up(int id, Duration time) {
    final p = _pointers.remove(id);
    if (p == null || p.rejected) {
      if (_pointers.isEmpty) _endGesture();
      return;
    }
    if (_locked) return;
    final remaining = _active.length;

    if (_twoFinger) {
      if (remaining > 0) {
        _ignoreRest = true;   // the finger left behind must not move the pointer
        return;
      }
      final quick = !_twoMoved && time - (_firstDown ?? time) < tapTime;
      if (quick && settings.tapToClick) _click('r');
      _endGesture();
      return;
    }

    if (_dragging) {
      sink.button('l', false);
      haptics.fire(HapticKind.drag);
      _lastTapUp = null;
    } else if (!p.moved && time - p.down < tapTime && settings.tapToClick) {
      _click('l');
      _lastTapUp = time;
    } else {
      _lastTapUp = null;
    }
    if (remaining == 0) _endGesture();
  }

  /// The system took the touch away (a call, a swipe from an edge): let go of everything.
  void cancel(int id) {
    _pointers.remove(id);
    if (_pointers.isEmpty) releaseAll();
  }

  /// Lets go of a held button and forgets every touch.
  void releaseAll() {
    if (_dragging) sink.button('l', false);
    _pointers.clear();
    _endGesture();
    _lastTapUp = null;
  }

  void _endGesture() {
    _dragging = _dragPending = _twoFinger = _twoMoved = _ignoreRest = false;
  }

  void _click(String button) {
    sink.button(button, true);
    sink.button(button, false);
    haptics.fire(button == 'r' ? HapticKind.rightClick : HapticKind.click);
  }

  /// Finger speed at which acceleration is fully on (dp per second): a quick flick.
  static const fastSwipe = 1500.0;

  /// Two touch events closer than this are treated as this far apart, so a pair reported in one frame cannot spike.
  static const minGapMs = 8.0;

  /// Faster finger movement moves the pointer further, the way a laptop's touchpad does. [fingerSpeed] is in dp per second.
  double gain(double fingerSpeed) {
    final t = (fingerSpeed / fastSwipe).clamp(0.0, 1.0);
    final ramp = t * t * (3 - 2 * t);   // smoothstep: slow stays steady, a flick gets the full boost
    return settings.speed * (1 + settings.acceleration.extra * ramp);
  }

  void _movePointer(Offset delta, Duration elapsed) {
    _speeds.add(delta.distance / (math.max(elapsed.inMicroseconds / 1000, minGapMs) / 1000));
    if (_speeds.length > 3) _speeds.removeAt(0);
    final speed = _speeds.reduce((a, b) => a + b) / _speeds.length;
    _moveTick += delta.distance;
    while (_moveTick >= moveTickEvery) {
      _moveTick -= moveTickEvery;
      haptics.fire(HapticKind.move);
    }
    final g = gain(speed);
    _rx += delta.dx * g;
    _ry += delta.dy * g;
    final dx = _rx.truncate(), dy = _ry.truncate();
    _rx -= dx;
    _ry -= dy;
    if (dx != 0 || dy != 0) sink.move(dx, dy);
  }

  void _scroll(Offset delta) {
    final sign = settings.naturalScroll ? -1.0 : 1.0;
    _sx += delta.dx * scrollUnitsPerPixel * settings.scrollSpeed * sign;
    _sy += delta.dy * scrollUnitsPerPixel * settings.scrollSpeed * sign;
    final x = _sx.truncate(), y = _sy.truncate();
    _sx -= x;
    _sy -= y;
    if (x != 0 || y != 0) sink.scroll(x, y);
    _tick += delta.distance;
    while (_tick >= tickEvery) {
      _tick -= tickEvery;
      haptics.fire(HapticKind.tick);
    }
  }

  /// For the scroll strip, which is a separate control: finger movement down the strip.
  void stripScroll(double dy) => _scroll(Offset(0, dy));

  /// The click buttons beside the pad; each press and release is passed on, so a held button can drag.
  void pressButton(String button, bool down) {
    if (down) haptics.fire(button == 'r' ? HapticKind.rightClick : HapticKind.click);
    sink.button(button, down);
  }
}

/// The Windows strip: slide a finger to step through the open windows, the way holding Alt and tapping Tab does. Windows
/// shows its own switcher on the PC's screen, and lifting the finger lets go of Alt, which picks the window selected.
class WindowScrubber {
  WindowScrubber({required this.keys, required this.haptics, this.step = 48, this.maxHold = const Duration(seconds: 20)});

  final KeySink keys;
  final Haptics haptics;

  /// Finger travel, in logical pixels, for one step.
  double step;

  /// Alt is let go after this long, whatever the finger is doing, so it can never stay held.
  final Duration maxHold;

  double _travel = 0;
  bool _holding = false;
  Timer? _limit;

  /// Whether Alt is held down on the PC right now.
  bool get holding => _holding;

  void start() => _travel = 0;

  /// Finger movement along the strip: down steps forward through the windows, up steps back.
  void update(double dy) {
    _travel += dy;
    while (_travel.abs() >= step) {
      final forward = _travel > 0;
      _travel += forward ? -step : step;
      _step(forward);
    }
  }

  void _step(bool forward) {
    if (!_holding) {
      // Only now, not when the finger lands: Alt pressed and released alone would open the window's menu.
      keys.key('Alt', true);
      _holding = true;
      _limit = Timer(maxHold, end);
    }
    if (!forward) keys.key('Shift', true);
    keys.key('Tab', true);
    keys.key('Tab', false);
    if (!forward) keys.key('Shift', false);
    haptics.fire(HapticKind.tick);
  }

  /// The finger lifted, the touch was cancelled, or the screen was left: pick the window that is selected.
  void end() {
    _limit?.cancel();
    _limit = null;
    _travel = 0;
    if (_holding) {
      _holding = false;
      keys.key('Alt', false);
    }
  }
}
