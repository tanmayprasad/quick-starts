
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quick_starts/pc/control_channel.dart';
import 'package:quick_starts/pc/haptics.dart';
import 'package:quick_starts/pc/pad.dart';

class _Sink implements PadSink {
  final log = <String>[];
  @override
  void move(int dx, int dy) => log.add('move $dx,$dy');
  @override
  void button(String button, bool down) => log.add('$button ${down ? 'down' : 'up'}');
  @override
  void scroll(int x, int y) => log.add('scroll $x,$y');
  List<String> get moves => log.where((l) => l.startsWith('move')).toList();
}

Duration ms(int v) => Duration(milliseconds: v);

void main() {
  late _Sink sink;
  late List<HapticKind> buzzes;
  late PadController pad;
  var clock = 0;

  PadController make({TouchGuard? guard, PadSettings settings = const PadSettings(speed: 1)}) {
    sink = _Sink();
    buzzes = [];
    clock = 0;
    return pad = PadController(
      sink: sink,
      haptics: Haptics(const HapticSettings(), play: (k, _) async => buzzes.add(k), clock: () => clock),
      guard: guard ?? const TouchGuard(screenWidth: 400),
      settings: settings,
    );
  }

  setUp(() => make());

  const centre = Offset(200, 300);

  test('a quick tap is a left click with a haptic tap', () {
    pad.down(1, centre, ms(0));
    pad.up(1, ms(100));
    expect(sink.log, ['l down', 'l up']);
    expect(buzzes, [HapticKind.touch, HapticKind.click], reason: 'a tick as the finger lands, a pulse for the click');
  });

  test('a slow touch, or one that moved, is not a click', () {
    pad.down(1, centre, ms(0));
    pad.up(1, ms(400));
    pad.down(2, centre, ms(1000));
    pad.move(2, centre + const Offset(20, 0), ms(1020));
    pad.up(2, ms(1050));
    expect(sink.log.where((l) => l.startsWith('l')), isEmpty);
  });

  test('with tap to click off a tap does nothing, but the buttons still work', () {
    make(settings: const PadSettings(speed: 1, tapToClick: false));
    pad.down(1, centre, ms(0));
    pad.up(1, ms(100));
    expect(sink.log, isEmpty);
    pad.pressButton('l', true);
    pad.pressButton('l', false);
    expect(sink.log, ['l down', 'l up']);
  });

  test('a resting finger inside the dead zone does not move the pointer, and still taps', () {
    pad.down(1, centre, ms(0));
    for (var i = 1; i <= 5; i++) {
      pad.move(1, centre + Offset(i * 1.0, 0), ms(i * 10));   // five pixels in all
    }
    expect(sink.moves, isEmpty);
    pad.up(1, ms(80));
    expect(sink.log, ['l down', 'l up']);
  });

  test('past the dead zone the pointer follows the finger', () {
    pad.down(1, centre, ms(0));
    pad.move(1, centre + const Offset(10, 0), ms(10));   // crosses the dead zone: nothing sent yet
    expect(sink.moves, isEmpty);
    pad.move(1, centre + const Offset(20, 5), ms(20));
    pad.move(1, centre + const Offset(30, 10), ms(30));
    expect(sink.moves, isNotEmpty);
    expect(sink.moves.every((m) => m.startsWith('move ') && !m.contains('-')), isTrue, reason: 'right and down');
    pad.up(1, ms(40));
    expect(sink.log.where((l) => l.startsWith('l')), isEmpty, reason: 'a drag of the finger is not a click');
  });

  test('a two finger tap is a right click', () {
    pad.down(1, centre, ms(0));
    pad.down(2, centre + const Offset(40, 0), ms(20));
    pad.up(1, ms(90));
    pad.up(2, ms(100));
    expect(sink.log, ['r down', 'r up']);
    expect(buzzes, [HapticKind.touch, HapticKind.rightClick], reason: 'one tick for the first finger, not for the second');
  });

  test('two fingers moving scroll, naturally, with ticks', () {
    pad.down(1, centre, ms(0));
    pad.down(2, centre + const Offset(40, 0), ms(10));
    for (var i = 1; i <= 20; i++) {
      clock += 60;
      pad.move(1, centre + Offset(0, -i * 8.0), ms(i * 16));
      pad.move(2, centre + Offset(40, -i * 8.0), ms(i * 16));
    }
    final scrolls = sink.log.where((l) => l.startsWith('scroll')).toList();
    expect(scrolls, isNotEmpty);
    expect(scrolls.every((s) => !s.startsWith('scroll 0,-') && !s.contains(',-')), isTrue, reason: 'fingers up scroll the page down');
    expect(buzzes.where((b) => b == HapticKind.tick), isNotEmpty);
    pad.up(1, ms(400));
    pad.up(2, ms(410));
    expect(sink.log.where((l) => l.startsWith('r')), isEmpty);
  });

  test('scroll sensitivity scales how far a page scrolls for the same finger movement', () {
    int total(double scrollSpeed) {
      make(settings: PadSettings(speed: 1, scrollSpeed: scrollSpeed));
      pad.down(1, centre, ms(0));
      pad.down(2, centre + const Offset(40, 0), ms(10));
      for (var i = 1; i <= 10; i++) {
        pad.move(1, centre + Offset(0, -i * 8.0), ms(i * 16));
        pad.move(2, centre + Offset(40, -i * 8.0), ms(i * 16));
      }
      return sink.log.where((l) => l.startsWith('scroll')).map((l) => int.parse(l.split(',').last).abs()).fold(0, (a, b) => a + b);
    }

    final normal = total(1.0), fast = total(2.0), slow = total(0.5);
    expect(fast, greaterThan(normal * 1.8));
    expect(slow, lessThan(normal * 0.6));
  });

  test('scrolling the other way round when natural scrolling is off', () {
    make(settings: const PadSettings(speed: 1, naturalScroll: false));
    pad.down(1, centre, ms(0));
    pad.down(2, centre + const Offset(40, 0), ms(10));
    for (var i = 1; i <= 5; i++) {
      pad.move(1, centre + Offset(0, -i * 8.0), ms(i * 16));
      pad.move(2, centre + Offset(40, -i * 8.0), ms(i * 16));
    }
    expect(sink.log.where((l) => l.startsWith('scroll')).every((s) => s.contains(',-')), isTrue);
  });

  test('tap, then touch and move, drags with the left button held', () {
    pad.down(1, centre, ms(0));
    pad.up(1, ms(80));
    sink.log.clear();
    buzzes.clear();
    pad.down(2, centre, ms(200));
    pad.move(2, centre + const Offset(15, 0), ms(220));
    expect(sink.log, ['l down']);
    expect(pad.dragging, isTrue);
    pad.move(2, centre + const Offset(40, 0), ms(240));
    expect(sink.moves, isNotEmpty);
    pad.up(2, ms(300));
    expect(sink.log.last, 'l up');
    expect(buzzes.where((b) => b != HapticKind.move), [HapticKind.touch, HapticKind.drag, HapticKind.drag]);
  });

  test('a second tap soon after the first is a second click, so a double click works', () {
    pad.down(1, centre, ms(0));
    pad.up(1, ms(80));
    pad.down(2, centre, ms(150));
    pad.up(2, ms(220));
    expect(sink.log, ['l down', 'l up', 'l down', 'l up']);
  });

  test('a touch long after a tap does not drag', () {
    pad.down(1, centre, ms(0));
    pad.up(1, ms(80));
    sink.log.clear();
    pad.down(2, centre, ms(1000));
    pad.move(2, centre + const Offset(30, 0), ms(1020));
    expect(sink.log.where((l) => l.startsWith('l')), isEmpty);
  });

  group('accidental touches', () {
    test('a large contact is a palm and is ignored', () {
      pad.down(1, centre, ms(0), radius: 40);
      pad.move(1, centre + const Offset(50, 0), ms(20));
      pad.up(1, ms(60));
      expect(sink.log, isEmpty);
    });

    test('a fingertip of normal size is not', () {
      pad.down(1, centre, ms(0), radius: 12);
      pad.up(1, ms(60));
      expect(sink.log, ['l down', 'l up']);
    });

    test('a touch that starts at the screen edge is ignored', () {
      pad.down(1, const Offset(10, 300), ms(0));
      pad.up(1, ms(60));
      pad.down(2, const Offset(392, 300), ms(100));
      pad.up(2, ms(160));
      expect(sink.log, isEmpty);
    });

    test('a finger that lands late while the first is moving is ignored', () {
      pad.down(1, centre, ms(0));
      pad.move(1, centre + const Offset(30, 0), ms(40));
      pad.move(1, centre + const Offset(60, 0), ms(80));
      final before = sink.log.length;
      pad.down(2, centre + const Offset(100, 0), ms(400));
      pad.move(2, centre + const Offset(100, -60), ms(420));
      pad.up(2, ms(440));
      pad.move(1, centre + const Offset(90, 0), ms(460));
      expect(sink.log.skip(before).where((l) => l.startsWith('scroll') || l.startsWith('r')), isEmpty);
      expect(sink.moves.length, greaterThan(1), reason: 'the first finger kept moving the pointer');
    });

    test('a third finger is ignored', () {
      pad.down(1, centre, ms(0));
      pad.down(2, centre + const Offset(40, 0), ms(20));
      pad.down(3, centre + const Offset(80, 0), ms(30));
      pad.up(3, ms(60));
      pad.up(1, ms(90));
      pad.up(2, ms(100));
      expect(sink.log, ['r down', 'r up']);
    });

    test('with the guards off a palm and an edge touch count', () {
      make(guard: const TouchGuard(palm: false, edge: false, screenWidth: 400));
      pad.down(1, const Offset(5, 300), ms(0), radius: 60);
      pad.up(1, ms(60));
      expect(sink.log, ['l down', 'l up']);
    });

    test('a locked pad ignores every touch, and locking lets go of a drag', () {
      pad.down(1, centre, ms(0));
      pad.up(1, ms(80));
      pad.down(2, centre, ms(150));
      pad.move(2, centre + const Offset(30, 0), ms(170));
      expect(pad.dragging, isTrue);
      sink.log.clear();
      pad.locked = true;
      expect(sink.log, ['l up']);
      pad.down(3, centre, ms(500));
      pad.up(3, ms(550));
      expect(sink.log, ['l up']);
      pad.locked = false;
      pad.down(4, centre, ms(900));
      pad.up(4, ms(950));
      expect(sink.log.skip(1), ['l down', 'l up']);
    });

    test('when the system cancels a touch, a held button is let go', () {
      pad.down(1, centre, ms(0));
      pad.up(1, ms(80));
      pad.down(2, centre, ms(150));
      pad.move(2, centre + const Offset(30, 0), ms(170));
      sink.log.clear();
      pad.cancel(2);
      expect(sink.log, ['l up']);
    });
  });

  group('haptics', () {
    test('ticks are capped at thirty a second', () {
      var played = 0;
      final haptics = Haptics(const HapticSettings(), play: (_, _) async => played++, clock: () => clock);
      clock = 0;
      for (var i = 0; i < 100; i++) {
        clock = i * 5;   // two hundred a second asked for
        haptics.fire(HapticKind.tick);
      }
      expect(played, inInclusiveRange(14, 17), reason: 'half a second at thirty a second');
    });

    test('off means silent, and scroll ticks can be switched off alone', () {
      var played = 0;
      final haptics = Haptics(const HapticSettings(enabled: false), play: (_, _) async => played++);
      for (final kind in HapticKind.values) {
        haptics.fire(kind);
      }
      expect(played, 0);

      haptics.settings = const HapticSettings(scrollTicks: false);
      haptics.fire(HapticKind.tick);
      expect(played, 0);
      haptics.fire(HapticKind.click);
      expect(played, 1);
    });

    test('what is played for each action: light uses the system ticks and heavy impact, strong the phone\'s own clicks', () async {
      TestWidgetsFlutterBinding.ensureInitialized();
      final messenger = TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger;
      const channel = MethodChannel('com.tmesto.quickstarts/haptics');
      final native = <String>[];
      final flutter = <String>[];
      var nativeAnswer = true;
      messenger.setMockMethodCallHandler(channel, (call) async {
        native.add((call.arguments as Map)['effect'] as String);
        return nativeAnswer;
      });
      messenger.setMockMethodCallHandler(SystemChannels.platform, (call) async {
        if (call.method == 'HapticFeedback.vibrate') flutter.add((call.arguments as String).replaceFirst('HapticFeedbackType.', ''));
        return null;
      });
      addTearDown(() {
        messenger.setMockMethodCallHandler(channel, null);
        messenger.setMockMethodCallHandler(SystemChannels.platform, null);
      });
      Future<void> play(HapticSettings settings, HapticKind kind) async {
        native.clear();
        flutter.clear();
        clock += 1000;
        Haptics(settings, clock: () => clock).fire(kind);
        await Future<void>.delayed(const Duration(milliseconds: 150));
      }

      const light = HapticSettings();
      await play(light, HapticKind.touch);
      expect(flutter, ['selectionClick']);
      await play(light, HapticKind.move);
      expect(flutter, ['selectionClick']);
      await play(light, HapticKind.tick);
      expect(flutter, ['selectionClick']);
      await play(light, HapticKind.click);
      expect(flutter, ['heavyImpact'], reason: 'the effect that was clearly felt, not the faint plain click');
      await play(light, HapticKind.drag);
      expect(flutter, ['heavyImpact']);
      await play(light, HapticKind.rightClick);
      expect(flutter, ['heavyImpact', 'heavyImpact'], reason: 'two pulses, so it differs from a click');
      expect(native, isEmpty, reason: 'light does not need the native side');

      const strong = HapticSettings(strong: true);
      await play(strong, HapticKind.click);
      expect(native, ['heavy']);
      expect(flutter, isEmpty);
      await play(strong, HapticKind.rightClick);
      expect(native, ['double']);
      await play(strong, HapticKind.touch);
      expect(flutter, ['mediumImpact']);

      // A phone that plays nothing natively still gets a click.
      nativeAnswer = false;
      await play(strong, HapticKind.click);
      expect(flutter, ['heavyImpact']);
    });

    test('the touch, movement and scroll ticks each have their own switch', () {
      final played = <HapticKind>[];
      Haptics make(HapticSettings s) => Haptics(s, play: (k, _) async => played.add(k), clock: () => clock += 1000);
      played.clear();
      var h = make(const HapticSettings(touch: false));
      h.fire(HapticKind.touch);
      h.fire(HapticKind.move);
      expect(played, [HapticKind.move]);
      played.clear();
      h = make(const HapticSettings(moveTicks: false));
      h.fire(HapticKind.move);
      h.fire(HapticKind.touch);
      expect(played, [HapticKind.touch]);
      played.clear();
      h = make(const HapticSettings(scrollTicks: false));
      h.fire(HapticKind.tick);
      h.fire(HapticKind.click);
      expect(played, [HapticKind.click]);
    });

    test('movement ticks are capped at thirty a second', () {
      var played = 0;
      final haptics = Haptics(const HapticSettings(), play: (_, _) async => played++, clock: () => clock);
      for (var i = 0; i < 100; i++) {
        clock = i * 5;
        haptics.fire(HapticKind.move);
      }
      expect(played, inInclusiveRange(14, 17), reason: 'half a second at thirty a second');
    });
  });

  group('the pad answers a touch and a move', () {
    test('a finger landing ticks once; a second finger does not tick again', () {
      pad.down(1, centre, ms(0));
      expect(buzzes, [HapticKind.touch]);
      pad.down(2, centre + const Offset(40, 0), ms(20));
      expect(buzzes, [HapticKind.touch]);
    });

    test('a palm, an edge touch and a locked pad are silent', () {
      pad.down(1, centre, ms(0), radius: 40);
      pad.down(2, const Offset(5, 300), ms(10));
      expect(buzzes, isEmpty);
      pad.locked = true;
      pad.down(3, centre, ms(20));
      expect(buzzes, isEmpty);
    });

    test('moving the pointer ticks every few millimetres, not for a resting finger', () {
      pad.down(1, centre, ms(0));
      buzzes.clear();
      for (var i = 1; i <= 4; i++) {
        pad.move(1, centre + Offset(i * 1.0, 0), ms(i * 10));   // inside the dead zone
      }
      expect(buzzes, isEmpty);
      for (var i = 1; i <= 20; i++) {
        clock += 100;
        pad.move(1, centre + Offset(10 + i * 10.0, 0), ms(100 + i * 16));
      }
      final ticks = buzzes.where((b) => b == HapticKind.move).length;
      expect(ticks, greaterThanOrEqualTo(14));
      expect(ticks, lessThanOrEqualTo(17), reason: 'about one per 12 px (Fine) of the 190 px travelled');
    });

    for (final (spacing, low, high) in [(TickSpacing.fine, 14, 17), (TickSpacing.normal, 8, 10), (TickSpacing.wide, 5, 8)]) {
      test('${spacing.label} spacing ticks about once per ${spacing.moveDistance} px', () {
        pad.haptics.settings = HapticSettings(spacing: spacing);
        pad.down(1, centre, ms(0));
        buzzes.clear();
        pad.move(1, centre + const Offset(10, 0), ms(10));
        for (var i = 1; i <= 20; i++) {
          clock += 100;
          pad.move(1, centre + Offset(10 + i * 10.0, 0), ms(100 + i * 16));
        }
        final ticks = buzzes.where((b) => b == HapticKind.move).length;
        expect(ticks, inInclusiveRange(low, high));
      });
    }

    test('no movement ticks when Feel movement is off', () {
      pad.haptics.settings = const HapticSettings(moveTicks: false);
      pad.down(1, centre, ms(0));
      buzzes.clear();
      pad.move(1, centre + const Offset(10, 0), ms(10));
      for (var i = 1; i <= 20; i++) {
        clock += 100;
        pad.move(1, centre + Offset(10 + i * 10.0, 0), ms(100 + i * 16));
      }
      expect(buzzes.where((b) => b == HapticKind.move), isEmpty);
    });
  });

  group('pointer acceleration', () {
    /// Total pointer travel in x for a swipe of 200 dp, as `steps` touch events `gapMs` apart.
    int travel(Acceleration a, {required int steps, required int gapMs}) {
      make(settings: PadSettings(speed: 1, acceleration: a));
      pad.down(1, centre, ms(0));
      var t = 0;
      pad.move(1, centre + const Offset(10, 0), ms(t += gapMs));   // leaves the dead zone
      sink.log.clear();
      final each = 200 / steps;
      for (var i = 1; i <= steps; i++) {
        pad.move(1, centre + Offset(10 + each * i, 0), ms(t += gapMs));
      }
      return sink.moves.map((m) => int.parse(m.substring(5).split(',').first)).fold(0, (a, b) => a + b);
    }

    test('Off is one steady speed, slow or fast', () {
      final slow = travel(Acceleration.off, steps: 40, gapMs: 50);   // 100 dp per second
      final fast = travel(Acceleration.off, steps: 20, gapMs: 4);    // 2500 dp per second
      expect(slow, closeTo(200, 6));
      expect(fast, closeTo(200, 6));
    });

    test('a fast swipe goes further than a slow one of the same length; a slow one is not boosted', () {
      final slow = travel(Acceleration.medium, steps: 40, gapMs: 50);
      final fast = travel(Acceleration.medium, steps: 20, gapMs: 4);
      expect(slow, closeTo(200, 12), reason: 'about 100 dp a second is barely accelerated');
      expect(fast, greaterThan(slow * 1.6), reason: 'a flick gets nearly double');
    });

    test('High goes further than Low, Low further than Off', () {
      final off = travel(Acceleration.off, steps: 20, gapMs: 5);
      final low = travel(Acceleration.low, steps: 20, gapMs: 5);
      final high = travel(Acceleration.high, steps: 20, gapMs: 5);
      expect(low, greaterThan(off));
      expect(high, greaterThan(low));
    });

    test('two events in the same millisecond do not spike the speed', () {
      make(settings: const PadSettings(speed: 1, acceleration: Acceleration.high));
      pad.down(1, centre, ms(0));
      pad.move(1, centre + const Offset(10, 0), ms(10));
      sink.log.clear();
      pad.move(1, centre + const Offset(14, 0), ms(10));   // 4 dp, no time at all
      final x = sink.moves.isEmpty ? 0 : int.parse(sink.moves.single.substring(5).split(',').first);
      expect(x, lessThan(9), reason: '4 dp over the 8 ms floor is 500 dp/s: well short of the 12 a flick would give');
    });
  });

  group('window strip', () {
    late List<String> keys;
    late List<HapticKind> ticks;
    late WindowScrubber scrubber;

    WindowScrubber makeScrubber({double step = 48, Duration maxHold = const Duration(seconds: 20)}) {
      keys = [];
      ticks = [];
      return scrubber = WindowScrubber(
        keys: _Keys(keys),
        haptics: Haptics(const HapticSettings(), play: (k, _) async => ticks.add(k), clock: () => clock += 100),
        step: step,
        maxHold: maxHold,
      );
    }

    setUp(() => makeScrubber());

    test('a touch that never reaches a step sends nothing, so Alt cannot open a menu', () {
      scrubber.start();
      scrubber.update(30);
      scrubber.end();
      expect(keys, isEmpty);
    });

    test('the first step down holds Alt and presses Tab; lifting lets go of Alt', () {
      scrubber.start();
      scrubber.update(50);
      expect(keys, ['Alt down', 'Tab down', 'Tab up']);
      expect(scrubber.holding, isTrue);
      scrubber.end();
      expect(keys.last, 'Alt up');
      expect(scrubber.holding, isFalse);
      expect(ticks, [HapticKind.tick]);
    });

    test('each further step is another Tab, and moving up steps back with Shift', () {
      scrubber.start();
      scrubber.update(100);   // two steps forward
      expect(keys, ['Alt down', 'Tab down', 'Tab up', 'Tab down', 'Tab up']);
      keys.clear();
      scrubber.update(-60);   // one back (the 4 left from before and 56 more make 52 up)
      expect(keys, ['Shift down', 'Tab down', 'Tab up', 'Shift up']);
      scrubber.end();
      expect(keys.last, 'Alt up');
    });

    test('the step is the sensitivity: a shorter step switches sooner', () {
      scrubber.step = 24;
      scrubber.start();
      scrubber.update(30);
      expect(keys.where((k) => k == 'Tab down'), hasLength(1));
      scrubber.update(30);   // 6 left over plus 30 is one more
      expect(keys.where((k) => k == 'Tab down'), hasLength(2));
    });

    test('small movements add up across updates', () {
      scrubber.start();
      for (var i = 0; i < 5; i++) {
        scrubber.update(10);
      }
      expect(keys.where((k) => k == 'Tab down'), hasLength(1));
    });

    test('ending twice, or with nothing held, sends nothing more', () {
      scrubber.start();
      scrubber.update(60);
      scrubber.end();
      final count = keys.length;
      scrubber.end();
      expect(keys, hasLength(count));
    });

    test('Alt is let go on its own if the touch lasts too long', () async {
      makeScrubber(maxHold: const Duration(milliseconds: 40));
      scrubber.start();
      scrubber.update(60);
      expect(scrubber.holding, isTrue);
      await Future<void>.delayed(const Duration(milliseconds: 120));
      expect(scrubber.holding, isFalse);
      expect(keys.last, 'Alt up');
    });
  });
}

class _Keys implements KeySink {
  _Keys(this.log);
  final List<String> log;
  @override
  void key(String name, bool down) => log.add('$name ${down ? 'down' : 'up'}');
}
