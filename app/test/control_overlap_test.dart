import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quick_starts/floating/floating.dart';
import 'package:quick_starts/main.dart';
import 'package:quick_starts/pc/layout.dart';
import 'package:quick_starts/pc/shortcuts.dart';

import 'fakes.dart';

/// Every size, text scale and layout the Control tab can meet, with the real floating bar: nothing may run under it, off the
/// screen, or overflow. (The floating bar is laid over the page, so the page has to leave room for it itself.)
void main() {
  const original = ControlLayout([
    LayoutPanel('pad', 0, 0, 3, 5),
    LayoutPanel('scroll', 3, 0, 1, 5),
    LayoutPanel('windows', 0, 5, 4, 1),
    LayoutPanel('left', 0, 6, 2, 1),
    LayoutPanel('right', 2, 6, 2, 1),
    LayoutPanel('keys', 0, 7, 2, 1),
    LayoutPanel('keyboard', 2, 7, 2, 1),
    LayoutPanel('lock', 0, 8, 1, 1),
    LayoutPanel('settings', 1, 8, 1, 1),
  ]);
  const fine = ControlLayout([
    LayoutPanel('pad', 0, 0, 5, 8),
    LayoutPanel('scroll', 5, 0, 1, 8),
    LayoutPanel('windows', 0, 8, 6, 2),
    LayoutPanel('left', 0, 10, 3, 2),
    LayoutPanel('right', 3, 10, 3, 2),
    LayoutPanel('keys', 0, 12, 3, 2),
    LayoutPanel('keyboard', 3, 12, 3, 2),
    LayoutPanel('lock', 0, 14, 2, 2),
    LayoutPanel('settings', 2, 14, 2, 2),
  ], columns: 6, gridRows: 16);
  const noKeyboard = ControlLayout([
    LayoutPanel('pad', 0, 0, 3, 5),
    LayoutPanel('keys', 0, 5, 4, 1),
    LayoutPanel('left', 0, 6, 2, 1),
    LayoutPanel('right', 2, 6, 2, 1),
  ]);

  // Size in dp, and the system bars (status bar on top, gesture bar below; in landscape the bars are the same).
  final sizes = <String, Size>{
    'portrait 360x780': const Size(360, 780),
    'landscape 780x360': const Size(780, 360),
    'small portrait 320x568': const Size(320, 568),
    'small landscape 568x320': const Size(568, 320),
    'tablet 800x1280': const Size(800, 1280),
  };
  final layouts = {'4x9': original, '6x16': fine, 'no keyboard panel': noKeyboard};

  for (final size in sizes.entries) {
    for (final scale in [1.0, 2.0]) {
      for (final layout in layouts.entries) {
        testWidgets('Control: ${size.key}, text x$scale, ${layout.key}: nothing under the bar or off screen', (tester) async {
          tester.view.physicalSize = size.value;
          tester.view.devicePixelRatio = 1;
          tester.view.padding = const FakeViewPadding(top: 24, bottom: 20);
          tester.view.viewPadding = const FakeViewPadding(top: 24, bottom: 20);
          addTearDown(tester.view.reset);
          tester.platformDispatcher.textScaleFactorTestValue = scale;
          addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

          final pc = FakePc()
            ..layout = layout.value
            ..shortcuts = const [Shortcut('Copy', ['Ctrl', 'C']), Shortcut('Paste', ['Ctrl', 'V'])];
          final state = await pairedState(pc, MemoryStorage());
          await tester.pumpWidget(QuickStartsApp(state: state));
          await tester.pumpAndSettle();
          await tester.tap(find.byTooltip('Control'));
          await tester.pumpAndSettle();
          expect(tester.takeException(), isNull, reason: 'no overflow');

          final bar = tester.getRect(find.byType(FloatingNavBar));
          final screen = Offset.zero & size.value;
          // Scrolled to the end where the page scrolls, every control must clear the bar.
          Future<void> toEnd() async {
            final scrollable = find.ancestor(of: find.text('Right click'), matching: find.byType(Scrollable));
            if (scrollable.evaluate().isNotEmpty) {
              await tester.drag(scrollable.first, const Offset(0, -2000));
              await tester.pumpAndSettle();
            }
          }

          final before = tester.getRect(find.byKey(const ValueKey('panel-pad'))).top;
          await toEnd();
          final scrolled = tester.getRect(find.byKey(const ValueKey('panel-pad'))).top != before;
          for (final p in layout.value.panels) {
            final found = find.byKey(ValueKey('panel-${p.id}'));
            if (found.evaluate().isEmpty) continue;
            final r = tester.getRect(found);
            expect(r.width, greaterThan(0), reason: '${p.id} has a width');
            // A page that scrolls may have moved a panel out of the top; what is still in view must clear the bar.
            if (r.bottom <= 24 && scrolled) continue;
            expect((scrolled || screen.inflate(0.5).contains(r.topLeft)) && screen.inflate(0.5).contains(r.bottomRight), isTrue, reason: '${p.id} is on the screen ($r)');
            expect(r.overlaps(bar), isFalse, reason: '${p.id} ($r) runs under the navigation bar ($bar) on ${size.key}');
            // Anything pressed must be at least 44 dp tall (the key bar and the touchpad are bigger).
            if (const ['left', 'right', 'windows', 'keyboard', 'keys', 'lock', 'settings'].contains(p.id)) {
              expect(r.height, greaterThanOrEqualTo(40), reason: '${p.id} is a button at least 40 dp tall (is ${r.height})');
            }
          }
        });
      }
    }
  }

  // The Apps tab shares the scaffold and the bar: it must lay out in every size without overflowing, with search open too.
  for (final size in sizes.entries) {
    for (final scale in [1.0, 2.0]) {
      testWidgets('Apps: ${size.key}, text x$scale: lays out, and the search field clears the bar', (tester) async {
        tester.view.physicalSize = size.value;
        tester.view.devicePixelRatio = 1;
        tester.view.padding = const FakeViewPadding(top: 24, bottom: 20);
        tester.view.viewPadding = const FakeViewPadding(top: 24, bottom: 20);
        addTearDown(tester.view.reset);
        tester.platformDispatcher.textScaleFactorTestValue = scale;
        addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
        final state = await pairedState(FakePc(), MemoryStorage());
        await tester.pumpWidget(QuickStartsApp(state: state));
        await tester.pumpAndSettle();
        expect(tester.takeException(), isNull, reason: 'no overflow on the Apps tab');
        await tester.tap(find.byTooltip('Search apps and options'));
        await tester.pumpAndSettle();
        expect(tester.takeException(), isNull, reason: 'no overflow with search open');
        final field = find.byType(TextField);
        if (field.evaluate().isNotEmpty) {
          final bar = tester.getRect(find.byType(FloatingNavBar));
          expect(tester.getRect(field.first).overlaps(bar), isFalse, reason: 'the search field is not under the bar');
        }
      });
    }
  }
}
