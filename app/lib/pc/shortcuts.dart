/// The items on the Control screen's key bar. They are set on the PC (the manager's Key bar page), which sends only the
/// ones switched on; this is how the phone reads them. Plain Dart.
library;

import 'control_channel.dart';

/// The key names the PC accepts (docs/protocol.md, "Control"). Anything else is refused there.
const controlKeyNames = <String>[
  'A', 'B', 'C', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O', 'P', 'Q', 'R', 'S', 'T', 'U', 'V', 'W', 'X', 'Y', 'Z',
  '0', '1', '2', '3', '4', '5', '6', '7', '8', '9',
  'F1', 'F2', 'F3', 'F4', 'F5', 'F6', 'F7', 'F8', 'F9', 'F10', 'F11', 'F12',
  'Esc', 'Tab', 'Enter', 'Backspace', 'Space', 'Delete', 'Insert',
  'Left', 'Up', 'Right', 'Down', 'Home', 'End', 'PageUp', 'PageDown',
  'Ctrl', 'Alt', 'Shift', 'Win', 'Print', 'Menu',
];

/// The keys that are held while another is pressed.
const modifierKeys = <String>['Ctrl', 'Alt', 'Shift', 'Win'];

/// One step of an item: keys pressed together, or text typed.
class ShortcutStep {
  const ShortcutStep.keys(List<String> this.keys)
      : text = null,
        wait = null;
  const ShortcutStep.text(String this.text)
      : keys = null,
        wait = null;
  const ShortcutStep.wait(int this.wait)
      : keys = null,
        text = null;
  final List<String>? keys;
  final String? text;

  /// A pause, in milliseconds, before the next step.
  final int? wait;

  /// Why this step cannot be run, or null when it is fine. The PC checks the same rules.
  String? get problem {
    final k = keys;
    final t = text;
    final w = wait;
    if (w != null) return w >= 50 && w <= 5000 ? null : 'A wait is between 50 and 5000 milliseconds.';
    if (k != null) {
      if (k.isEmpty) return 'Choose a key.';
      if (k.length > 4) return 'A shortcut can have at most four keys.';
      if (k.any((x) => !controlKeyNames.contains(x))) return 'One of the keys is not one this PC can press.';
      if (k.toSet().length != k.length) return 'A key is used twice.';
      if (k.length == 1) return null;
      if (modifierKeys.contains(k.last)) return 'End the shortcut with a key that is not a modifier.';
      if (k.take(k.length - 1).any((x) => !modifierKeys.contains(x))) return 'Only Ctrl, Alt, Shift and Win can be held while the last key is pressed.';
      return null;
    }
    if (t == null || t.isEmpty) return 'Type some text.';
    if (t.length > 100) return 'Text can have at most 100 characters.';
    if (t.runes.any((r) => r < 0x20 || r == 0x7f)) return 'Text cannot contain new lines.';
    return null;
  }

  static ShortcutStep? fromJson(Object? json) {
    if (json is! Map<String, dynamic>) return null;
    final keys = json['keys'];
    final text = json['text'];
    final wait = json['wait'];
    if (wait != null) {
      if (wait is! int || keys != null || text != null) return null;
      final w = ShortcutStep.wait(wait);
      return w.problem == null ? w : null;
    }
    final step = keys is List && keys.isNotEmpty && keys.every((k) => k is String) && text == null
        ? ShortcutStep.keys(keys.cast<String>())
        : text is String && (keys == null || (keys is List && keys.isEmpty))
            ? ShortcutStep.text(text)
            : null;
    return step != null && step.problem == null ? step : null;
  }

  @override
  bool operator ==(Object other) => other is ShortcutStep && other.text == text && other.wait == wait && (other.keys?.join('+') ?? '') == (keys?.join('+') ?? '');

  @override
  int get hashCode => Object.hash(text, wait, keys?.join('+'));
}

/// One item on the bar. One key (Esc) presses that key; one modifier (Ctrl) is held for the next key; two to four keys
/// (Ctrl+V) are pressed together. An item can also run several [steps] in a row (Win+R, type notepad, Enter).
class Shortcut {
  const Shortcut(this.label, this.keys, [this.steps]);
  final String label;

  /// The first keys step; kept for a PC that only knows the older format.
  final List<String> keys;

  /// The steps to run, when there are several. Null means [keys] is the one step.
  final List<ShortcutStep>? steps;

  static const maxSteps = 10;

  /// What to run: the steps, or the keys as one step.
  List<ShortcutStep> get allSteps => steps != null && steps!.isNotEmpty ? steps! : [ShortcutStep.keys(keys)];

  /// More than one step, so a press runs a short script.
  bool get isSequence => allSteps.length > 1;

  /// A modifier on its own: it stays down until the next key.
  bool get isSticky => !isSequence && steps == null && keys.length == 1 && modifierKeys.contains(keys.first);

  /// A single key that is not a modifier.
  bool get isKey => !isSequence && steps == null && keys.length == 1 && !isSticky;

  /// Why this cannot be used, or null when it is fine. The PC checks the same rules.
  String? get problem {
    if (label.trim().isEmpty) return 'Give it a name.';
    if (allSteps.length > maxSteps) return 'A shortcut can have at most $maxSteps steps.';
    for (final step in allSteps) {
      final p = step.problem;
      if (p != null) return p;
    }
    return null;
  }

  bool get isValid => problem == null;

  /// "Ctrl+V", or for several steps "Win+R, then types notepad, then Enter".
  String get combo => allSteps.map((s) => s.wait != null ? 'waits ${(s.wait! / 1000).toStringAsFixed(s.wait! % 1000 == 0 ? 0 : (s.wait! % 100 == 0 ? 1 : 2))} s' : s.keys?.join('+') ?? 'types ${s.text}').join(', then ');

  Map<String, dynamic> toJson() => {'label': label, 'keys': keys};

  /// Null when the data is not an item, so one damaged entry loses itself and not the whole bar.
  static Shortcut? fromJson(Object? json) {
    if (json is! Map<String, dynamic>) return null;
    final label = json['label'];
    final keys = json['keys'];
    if (label is! String) return null;
    final rawSteps = json['steps'];
    if (rawSteps is List && rawSteps.isNotEmpty) {
      final steps = [for (final raw in rawSteps) ?ShortcutStep.fromJson(raw)];
      if (steps.length != rawSteps.length) return null;   // a damaged step: the item would do the wrong thing
      final first = steps.where((s) => s.keys != null).firstOrNull?.keys ?? const <String>[];
      final shortcut = Shortcut(label, first, steps.length == 1 && steps.first.keys != null ? null : steps);
      return shortcut.isValid ? shortcut : null;
    }
    if (keys is! List || keys.any((k) => k is! String)) return null;
    final shortcut = Shortcut(label, keys.cast<String>());
    return shortcut.isValid ? shortcut : null;
  }

  @override
  bool operator ==(Object other) => other is Shortcut && other.label == label && other.combo == combo;

  @override
  int get hashCode => Object.hash(label, combo);
}

/// Runs an item's steps in order, a short pause between them so the PC can act on one before the next arrives. Stops when
/// [channel] gives nothing (the connection closed), and returns how many steps ran.
Future<int> runShortcut(Shortcut shortcut, ControlChannel? Function() channel, {Duration gap = const Duration(milliseconds: 60)}) async {
  var ran = 0;
  final steps = shortcut.allSteps;
  for (var i = 0; i < steps.length; i++) {
    final c = channel();
    if (c == null) break;
    final step = steps[i];
    final text = step.text;
    final keys = step.keys;
    final wait = step.wait;
    if (wait != null) {
      await Future<void>.delayed(Duration(milliseconds: wait));
      ran++;
      continue;
    }
    if (text != null) {
      c.text(text);
    } else if (keys != null && keys.length == 1) {
      c.key(keys.first, true);
      c.key(keys.first, false);
    } else if (keys != null) {
      c.shortcut(keys);
    }
    ran++;
    if (i < steps.length - 1 && steps[i + 1].wait == null) await Future<void>.delayed(gap);
  }
  return ran;
}

/// What an older PC that sends no bar of its own gets: the same as the PC's original bar.
const defaultShortcuts = <Shortcut>[
  Shortcut('Esc', ['Esc']),
  Shortcut('Tab', ['Tab']),
  Shortcut('Enter', ['Enter']),
  Shortcut('Bksp', ['Backspace']),
  Shortcut('Del', ['Delete']),
  Shortcut('←', ['Left']),
  Shortcut('↑', ['Up']),
  Shortcut('↓', ['Down']),
  Shortcut('→', ['Right']),
  Shortcut('Copy', ['Ctrl', 'C']),
  Shortcut('Paste', ['Ctrl', 'V']),
  Shortcut('Cut', ['Ctrl', 'X']),
  Shortcut('Undo', ['Ctrl', 'Z']),
  Shortcut('Select all', ['Ctrl', 'A']),
  Shortcut('Save', ['Ctrl', 'S']),
  Shortcut('Switch window', ['Alt', 'Tab']),
  Shortcut('Task view', ['Win', 'Tab']),
  Shortcut('Show desktop', ['Win', 'D']),
  Shortcut('Screenshot', ['Win', 'Shift', 'S']),
];

/// The bar the PC sent. A damaged entry is dropped on its own; an empty list is an empty bar.
List<Shortcut> parseShortcuts(Object? json) => json is List ? [for (final item in json) ?Shortcut.fromJson(item)] : const [];
