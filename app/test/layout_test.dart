import 'package:flutter_test/flutter_test.dart';
import 'package:quick_starts/pc/layout.dart';
import 'package:quick_starts/pc/shortcuts.dart';

import 'fakes.dart';

Map<String, dynamic> panel(String id, int x, int y, int w, int h) => {'id': id, 'x': x, 'y': y, 'w': w, 'h': h};

void main() {
  test('the PC\'s grid is read panel by panel', () {
    final layout = ControlLayout.parse({
      'columns': 4,
      'panels': [panel('pad', 0, 0, 3, 5), panel('scroll', 3, 0, 1, 5), panel('keyboard', 0, 5, 4, 1)],
    });
    expect(layout.panels.length, 3);
    expect(layout.of('keyboard')!.w, 4);
    expect(layout.rows, 6);
    expect(layout.has('windows'), isFalse);
  });

  test('anything damaged is dropped, and no touchpad means the original screen', () {
    final layout = ControlLayout.parse({
      'panels': [
        panel('pad', 0, 0, 3, 3),
        panel('evil', 0, 3, 1, 1),
        panel('keys', 3, 0, 5, 1), // off the grid
        panel('windows', 0, 2, 4, 1), // overlaps the pad
        {'id': 'left', 'x': 'a'},
        'junk',
      ],
    });
    expect(layout.panels.map((p) => p.id), ['pad']);
    expect(ControlLayout.parse({'panels': [panel('keys', 0, 0, 2, 1)]}), same(ControlLayout.original));
    expect(ControlLayout.parse('nope'), same(ControlLayout.original));
    expect(ControlLayout.parse({'panels': 5}), same(ControlLayout.original));
    expect(ControlLayout.parse({'panels': [panel('pad', 0, 0, 1, 1)]}), same(ControlLayout.original), reason: 'a touchpad under 2 by 2 is not valid');
  });

  test('the original screen is a valid grid with no overlaps', () {
    final panels = ControlLayout.original.panels;
    for (final p in panels) {
      expect(p.isValid(), isTrue, reason: p.id);
    }
    for (var i = 0; i < panels.length; i++) {
      for (var j = i + 1; j < panels.length; j++) {
        expect(panels[i].overlaps(panels[j]), isFalse);
      }
    }
  });

  test('with the keyboard up, the rows with the key bar and the keyboard button move to the bottom', () {
    const layout = ControlLayout([
      LayoutPanel('keys', 0, 0, 2, 1),
      LayoutPanel('keyboard', 2, 0, 2, 1),
      LayoutPanel('pad', 0, 1, 4, 4),
      LayoutPanel('left', 0, 5, 2, 1),
      LayoutPanel('right', 2, 5, 2, 1),
    ]);
    expect(layout.rowOrder(keyboardUp: false), [0, 1, 2, 3, 4, 5]);
    expect(layout.rowOrder(keyboardUp: true), [1, 2, 3, 4, 5, 0]);
    expect(layout.rowGrows(0), isFalse);
    expect(layout.rowGrows(2), isTrue);
  });

  group('a wait step', () {
    final slow = {
      'label': 'Slow',
      'keys': ['Win', 'R'],
      'steps': [
        {'keys': ['Win', 'R']},
        {'wait': 300},
        {'text': 'notepad'},
      ],
    };

    test('is read, described and validated', () {
      final s = Shortcut.fromJson(slow)!;
      expect(s.allSteps[1].wait, 300);
      expect(s.combo, 'Win+R, then waits 0.3 s, then types notepad');
      expect(Shortcut.fromJson({...slow, 'steps': [{'wait': 10}]}), isNull);
      expect(Shortcut.fromJson({...slow, 'steps': [{'wait': 5001}]}), isNull);
      expect(Shortcut.fromJson({...slow, 'steps': [{'wait': 100, 'text': 'x'}]}), isNull);
    });

    test('is waited for before the next step, then the rest goes on', () async {
      final channel = FakeChannel();
      final stopwatch = Stopwatch()..start();
      final ran = await runShortcut(Shortcut.fromJson(slow)!, () => channel, gap: Duration.zero);
      expect(ran, 3);
      expect(stopwatch.elapsedMilliseconds, greaterThanOrEqualTo(280));
      expect(channel.log, ['shortcut Win+R', 'text notepad']);
    });
  });

  test('the finer grid the new PC sends is read with its own size', () {
    final layout = ControlLayout.parse({
      'columns': 6,
      'rows': 16,
      'panels': [panel('pad', 0, 0, 5, 8), panel('scroll', 5, 0, 1, 8), panel('windows', 0, 8, 6, 2), panel('keys', 0, 14, 3, 2)],
    });
    expect(layout.columns, 6);
    expect(layout.gridRows, 16);
    expect(layout.panels.length, 4);
    expect(layout.of('windows')!.w, 6, reason: '6 wide is on this grid, though it would be off the first one');
    expect(layout.rows, 16);
  });

  test('an older PC sends no rows: it is the first 4 by 9 grid', () {
    final layout = ControlLayout.parse({
      'columns': 4,
      'panels': [panel('pad', 0, 0, 3, 5), panel('keys', 0, 5, 5, 1)],
    });
    expect(layout.columns, 4);
    expect(layout.gridRows, 9);
    expect(layout.has('keys'), isFalse, reason: 'five wide does not fit four columns');
  });
}
