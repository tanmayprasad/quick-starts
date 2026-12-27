import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quick_starts/main.dart';
import 'package:quick_starts/pc/client.dart';
import 'package:quick_starts/state.dart';

import 'fakes.dart';

void main() {
  FakePc busyPc() => FakePc()
    ..running.addAll(['a1', 'a2'])
    ..pinned.add('a0')
    ..groups.add(const PcGroup(id: 'g', name: 'Game night', appIds: ['a1', 'a2']));

  for (final brightness in Brightness.values) {
    for (final scale in [1.0, 2.0]) {
      testWidgets('every screen is accessible: ${brightness.name}, text x$scale', (tester) async {
        final semantics = tester.ensureSemantics();
        tester.view.physicalSize = const Size(360, 780);
        tester.view.devicePixelRatio = 1;
        tester.platformDispatcher.platformBrightnessTestValue = brightness;
        tester.platformDispatcher.textScaleFactorTestValue = scale;
        addTearDown(tester.view.reset);
        addTearDown(tester.platformDispatcher.clearAllTestValues);

        await tester.pumpWidget(QuickStartsApp(state: await pairedState(busyPc())));
        await tester.pumpAndSettle();

        Future<void> check(String screen) async {
          expect(tester.takeException(), isNull, reason: '$screen overflows');
          await expectLater(tester, meetsGuideline(androidTapTargetGuideline), reason: screen);
          await expectLater(tester, meetsGuideline(labeledTapTargetGuideline), reason: screen);
          await expectLater(tester, meetsGuideline(textContrastGuideline), reason: screen);
        }

        await check('Apps');

        // The menu with the PC options.
        await tester.tap(find.byTooltip('PC options'));
        await tester.pumpAndSettle();
        await check('PC options menu');
        await tester.sendKeyEvent(LogicalKeyboardKey.escape);
        await tester.pumpAndSettle();

        // The Open filter.
        await tester.ensureVisible(find.textContaining('Open ·'));
        await tester.tap(find.textContaining('Open ·'));
        await tester.pumpAndSettle();
        await check('Open');

        // Search finds apps and options together.
        await tester.tap(find.byTooltip('Search apps and options'));
        await tester.pumpAndSettle();
        await tester.enterText(find.byType(TextField), 'o');
        await tester.pumpAndSettle();
        await check('Search');
        await tester.tap(find.byTooltip('Close search'));
        await tester.pumpAndSettle();

        // The sort and filter sheet, and the card for something not built yet.
        await tester.tap(find.byTooltip('Sort and filter'));
        await tester.pumpAndSettle();
        await check('Sort and filter');
        await tester.sendKeyEvent(LogicalKeyboardKey.escape); // closes the sheet; its top may be under large text
        await tester.pumpAndSettle();
        await tester.tap(find.byTooltip('Dock, coming soon'));
        await tester.pumpAndSettle();
        await check('Coming soon');
        await tester.sendKeyEvent(LogicalKeyboardKey.escape);
        await tester.pumpAndSettle();

        // Control, its settings, and the shortcut editor.
        await tester.tap(find.byTooltip('Control'));
        await tester.pumpAndSettle();
        await check('Control');
        await tester.ensureVisible(find.byTooltip('Settings'));   // at large text the grid scrolls
        await tester.pumpAndSettle();
        await tester.tap(find.byTooltip('Settings'));
        await tester.pumpAndSettle();
        await check('Settings');
        await tester.pageBack();
        await tester.pumpAndSettle();
        semantics.dispose();
      });
    }
  }

  testWidgets('the pairing screen is accessible with large text', (tester) async {
    final semantics = tester.ensureSemantics();
    tester.view.physicalSize = const Size(360, 780);
    tester.view.devicePixelRatio = 1;
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.view.reset);
    addTearDown(tester.platformDispatcher.clearAllTestValues);

    final state = AppState(storage: MemoryStorage(), discover: (_) async => []);
    await state.load();
    await tester.pumpWidget(QuickStartsApp(state: state));
    await tester.pumpAndSettle();

    expect(tester.takeException(), isNull);
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
    await expectLater(tester, meetsGuideline(textContrastGuideline));
    semantics.dispose();
  });
}
