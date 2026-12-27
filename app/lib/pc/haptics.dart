/// Short vibrations for the touchpad, in the spirit of the Steam Deck's trackpads: a tick when a finger lands, soft ticks as
/// it moves, a firm pulse for a click, two for a right click, a heavy one for a drag. Plain Dart plus Flutter's
/// `HapticFeedback`, which is what this phone is known to play clearly; "Strong" asks the phone for its own heavy click.
library;

import 'package:flutter/services.dart';

enum HapticKind { touch, move, click, rightClick, drag, tick }

/// How far a finger travels between two ticks: Fine is the closest, Wide the old spacing.
enum TickSpacing {
  fine(12, 'Fine'),
  normal(20, 'Normal'),
  wide(28, 'Wide');

  const TickSpacing(this.moveDistance, this.label);

  /// Finger travel, in logical pixels, for one tick while the pointer moves.
  final double moveDistance;
  final String label;

  /// Scrolling ticks a little further apart than the pointer does.
  double get scrollDistance => moveDistance * 1.5;
}

class HapticSettings {
  const HapticSettings({this.enabled = true, this.strong = false, this.scrollTicks = true, this.touch = true, this.moveTicks = true, this.spacing = TickSpacing.fine});
  final bool enabled, strong, scrollTicks, touch, moveTicks;
  final TickSpacing spacing;

  HapticSettings copyWith({bool? enabled, bool? strong, bool? scrollTicks, bool? touch, bool? moveTicks, TickSpacing? spacing}) => HapticSettings(
      enabled: enabled ?? this.enabled,
      strong: strong ?? this.strong,
      scrollTicks: scrollTicks ?? this.scrollTicks,
      touch: touch ?? this.touch,
      moveTicks: moveTicks ?? this.moveTicks,
      spacing: spacing ?? this.spacing);

  Map<String, dynamic> toJson() => {'enabled': enabled, 'strong': strong, 'scrollTicks': scrollTicks, 'touch': touch, 'moveTicks': moveTicks, 'spacing': spacing.name};

  static HapticSettings fromJson(Object? json) => json is Map<String, dynamic>
      ? HapticSettings(
          enabled: json['enabled'] != false,
          strong: json['strong'] == true,
          scrollTicks: json['scrollTicks'] != false,
          touch: json['touch'] != false,
          moveTicks: json['moveTicks'] != false,
          spacing: TickSpacing.values.asNameMap()[json['spacing']] ?? TickSpacing.fine)
      : const HapticSettings();
}

class Haptics {
  Haptics(this.settings, {Future<void> Function(HapticKind kind, bool strong)? play, int Function()? clock})
      : _play = play ?? _platform,
        _now = clock ?? (() => DateTime.now().millisecondsSinceEpoch);

  HapticSettings settings;
  final Future<void> Function(HapticKind kind, bool strong) _play;
  final int Function() _now;
  int _lastTick = -1000, _lastMove = -1000;

  /// Never more than this many ticks a second while scrolling or stepping, and while moving, so a fast finger feels like
  /// texture and cannot buzz.
  static const maxTicksPerSecond = 30;
  static const maxMoveTicksPerSecond = 30;

  void fire(HapticKind kind) {
    if (!settings.enabled) return;
    switch (kind) {
      case HapticKind.touch:
        if (!settings.touch) return;
      case HapticKind.move:
        if (!settings.moveTicks) return;
        final now = _now();
        if (now - _lastMove < 1000 ~/ maxMoveTicksPerSecond) return;
        _lastMove = now;
      case HapticKind.tick:
        if (!settings.scrollTicks) return;
        final now = _now();
        if (now - _lastTick < 1000 ~/ maxTicksPerSecond) return;
        _lastTick = now;
      case HapticKind.click || HapticKind.rightClick || HapticKind.drag:
        break;
    }
    _play(kind, settings.strong);
  }

  static const _channel = MethodChannel('com.tmesto.quickstarts/haptics');

  /// The phone's own effect by name ("heavy", "double", "click", "tick"); false when it has none to play.
  static Future<bool> _native(String effect) async {
    try {
      return await _channel.invokeMethod<bool>('play', {'effect': effect}) == true;
    } on MissingPluginException {
      return false;   // no native side (tests, other platforms)
    } on PlatformException {
      return false;
    }
  }

  /// Light: the system ticks and the heavy impact, the effects that were clearly felt on the phone this was built on.
  /// Strong: the phone's own heavy and double clicks for the pulses, and a firmer tick.
  static Future<void> _platform(HapticKind kind, bool strong) async {
    switch (kind) {
      case HapticKind.touch || HapticKind.move || HapticKind.tick:
        return strong ? HapticFeedback.mediumImpact() : HapticFeedback.selectionClick();
      case HapticKind.click || HapticKind.drag:
        if (strong && await _native('heavy')) return;
        return HapticFeedback.heavyImpact();
      case HapticKind.rightClick:
        if (strong && await _native('double')) return;
        // Two quick pulses, so it feels different from a click.
        await HapticFeedback.heavyImpact();
        await Future<void>.delayed(const Duration(milliseconds: 70));
        return HapticFeedback.heavyImpact();
    }
  }
}
