import 'package:flutter/material.dart';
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
      testWidgets('every tab is accessible: ${brightness.name}, text x$scale', (tester) async {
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
        for (final tab in ['Running', 'PC']) {
          await tester.tap(find.byTooltip(tab));
          await tester.pumpAndSettle();
          await check(tab);
        }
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
