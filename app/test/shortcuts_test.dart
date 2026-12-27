import 'package:flutter_test/flutter_test.dart';
import 'fakes.dart';
import 'package:quick_starts/pc/control.dart';
import 'package:quick_starts/pc/haptics.dart';
import 'package:quick_starts/pc/pad.dart' show Acceleration;
import 'package:quick_starts/pc/shortcuts.dart';

void main() {
  test('every item of the built-in bar is valid, for a PC that sends none', () {
    for (final s in defaultShortcuts) {
      expect(s.problem, isNull, reason: s.label);
    }
    expect(defaultShortcuts.map((s) => s.combo), containsAll(['Esc', 'Left', 'Ctrl+V', 'Win+Tab']));
    expect(defaultShortcuts.where((s) => s.isSticky), isEmpty, reason: 'the held modifiers are off until switched on at the PC');
  });

  test('a key, a held modifier and a shortcut are told apart', () {
    expect(const Shortcut('Esc', ['Esc']).isKey, isTrue);
    expect(const Shortcut('Ctrl', ['Ctrl']).isSticky, isTrue);
    expect(const Shortcut('Ctrl', ['Ctrl']).isKey, isFalse);
    const paste = Shortcut('Paste', ['Ctrl', 'V']);
    expect(paste.isKey || paste.isSticky, isFalse);
  });

  test('what the PC sends is read, and a damaged entry is dropped alone', () {
    final json = [
      const Shortcut('Paste', ['Ctrl', 'V']).toJson(),
      {'label': 'Broken', 'keys': 'Ctrl+V'},
      42,
      {'label': 'Bad key', 'keys': ['Ctrl', 'Fn']},
      const Shortcut('Close tab', ['Ctrl', 'W']).toJson(),
    ];
    expect(parseShortcuts(json).map((s) => s.label), ['Paste', 'Close tab']);
    expect(parseShortcuts(null), isEmpty);
    expect(parseShortcuts([]), isEmpty, reason: 'nothing switched on is an empty bar');
  });

  test('a shortcut that cannot be pressed says why', () {
    expect(const Shortcut('One', ['V']).problem, isNull, reason: 'a single key is fine');
    expect(const Shortcut('None', []).problem, contains('Choose a key'));
    expect(const Shortcut('Held', ['Ctrl', 'Shift']).problem, contains('not a modifier'));
    expect(const Shortcut('', ['Ctrl', 'V']).problem, contains('name'));
  });

  test('the touchpad settings round trip, and missing or odd values fall back', () {
    const prefs = ControlPrefs(
      speed: 2.5,
      tapToClick: false,
      naturalScroll: false,
      scrollSpeed: 2.5,
      palmRejection: false,
      edgeGuard: false,
      haptics: HapticSettings(enabled: false, strong: true, scrollTicks: false, touch: false, moveTicks: false),
      windowStrip: false,
      windowSensitivity: 1.5,
    );
    final again = ControlPrefs.fromJson(prefs.toJson());
    expect(again.speed, 2.5);
    expect(again.acceleration, Acceleration.medium);
    expect(ControlPrefs.fromJson(const ControlPrefs(acceleration: Acceleration.high).toJson()).acceleration, Acceleration.high);
    expect(ControlPrefs.fromJson({'acceleration': 'warp'}).acceleration, Acceleration.medium);
    expect(ControlPrefs.fromJson({'speed': 1.0}).acceleration, Acceleration.medium, reason: 'an older saved file');
    expect(again.tapToClick, isFalse);
    expect(again.naturalScroll, isFalse);
    expect(again.scrollSpeed, 2.5);
    expect(ControlPrefs.fromJson({'speed': 1.0}).scrollSpeed, 1.0, reason: 'an older saved file');
    expect(ControlPrefs.fromJson({'scrollSpeed': 99}).scrollSpeed, 3.0);
    expect(again.palmRejection, isFalse);
    expect(again.edgeGuard, isFalse);
    expect(again.haptics.enabled, isFalse);
    expect(again.haptics.strong, isTrue);
    expect(again.haptics.scrollTicks, isFalse);
    expect(again.haptics.touch, isFalse);
    expect(again.haptics.moveTicks, isFalse);
    expect(again.windowStrip, isFalse);
    expect(again.windowSensitivity, 1.5);
    expect(again.windowStep, 32, reason: 'faster means a shorter step');

    final fresh = ControlPrefs.fromJson(null);
    expect(fresh.tapToClick && fresh.palmRejection && fresh.edgeGuard && fresh.haptics.enabled && fresh.windowStrip, isTrue, reason: 'protection, haptics and the bar are on by default');
    expect(fresh.haptics.touch && fresh.haptics.moveTicks && fresh.haptics.scrollTicks, isTrue, reason: 'touch, movement and scrolling are felt by default');
    expect(fresh.windowStep, 48);
    expect(ControlPrefs.fromJson({'speed': 99}).speed, 3.0);
    expect(ControlPrefs.fromJson({'speed': 'fast'}).speed, 1.5);
    expect(ControlPrefs.fromJson({'windowSensitivity': 9}).windowStep, 24);
    expect(ControlPrefs.fromJson({'windowSensitivity': 0}).windowStep, 96);
  });

  group('items with several steps', () {
    final notepad = {
      'label': 'Notepad',
      'keys': ['Win', 'R'],
      'steps': [
        {'keys': ['Win', 'R']},
        {'text': 'notepad'},
        {'keys': ['Enter']},
      ],
    };

    test('are read from the PC, with their steps in order', () {
      final s = Shortcut.fromJson(notepad)!;
      expect(s.isSequence, isTrue);
      expect(s.allSteps.length, 3);
      expect(s.allSteps[1].text, 'notepad');
      expect(s.combo, 'Win+R, then types notepad, then Enter');
      expect(s.isKey || s.isSticky, isFalse);
    });

    test('an item without steps is one step, and a damaged step drops the item', () {
      expect(Shortcut.fromJson({'label': 'Paste', 'keys': ['Ctrl', 'V']})!.allSteps.length, 1);
      expect(Shortcut.fromJson({...notepad, 'steps': [{'keys': ['Win', 'R']}, {'keys': ['Nope']}]}), isNull);
      expect(Shortcut.fromJson({...notepad, 'steps': [{'keys': ['Win'], 'text': 'x'}]}), isNull);
      expect(Shortcut.fromJson({...notepad, 'steps': [{'text': 'a\nb'}]}), isNull);
    });

    test('run in order, key by key, with a pause between', () async {
      final channel = FakeChannel();
      final ran = await runShortcut(Shortcut.fromJson(notepad)!, () => channel, gap: Duration.zero);
      expect(ran, 3);
      expect(channel.log, ['shortcut Win+R', 'text notepad', 'key Enter down', 'key Enter up']);
    });

    test('stop when the connection is gone', () async {
      final channel = FakeChannel();
      FakeChannel? live = channel;
      final future = runShortcut(Shortcut.fromJson(notepad)!, () => live, gap: const Duration(milliseconds: 20));
      live = null;   // dropped after the first step
      expect(await future, 1);
      expect(channel.log, ['shortcut Win+R']);
    });
  });
}
