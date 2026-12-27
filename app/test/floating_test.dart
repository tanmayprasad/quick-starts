import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quick_starts/floating/floating.dart';
import 'package:quick_starts/main.dart';

import 'fakes.dart';

void main() {
  Future<void> phone(WidgetTester tester, {Size size = const Size(390, 844)}) async {
    tester.view.physicalSize = size;
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(QuickStartsApp(state: await pairedState()));
    await tester.pumpAndSettle();
  }

  int shownDestinations() => find.byIcon(Icons.grid_view_rounded).evaluate().length +
      find.byIcon(Icons.mouse_rounded).evaluate().length +
      find.byIcon(Icons.desktop_windows_rounded).evaluate().length;

  testWidgets('a destination that is not built yet is dimmed, says so, and explains when tapped', (tester) async {
    final handle = tester.ensureSemantics();
    await phone(tester);
    expect(find.text('Soon'), findsOneWidget);
    expect(find.bySemanticsLabel('Dock, coming soon'), findsOneWidget);
    expect(find.bySemanticsLabel('Control'), findsWidgets, reason: 'Control is built and is not marked');

    await tester.tap(find.byTooltip('Dock, coming soon'));
    await tester.pumpAndSettle();
    expect(find.textContaining('turn the phone into a dock', findRichText: true).evaluate().isEmpty && find.textContaining('dock with several screens').evaluate().isEmpty, isFalse);
    await tester.tap(find.text('Got it'));
    await tester.pumpAndSettle();
    expect(find.text('Apps'), findsNothing, reason: 'the selection did not move; the Apps screen is still showing');
    expect(find.text('Sample PC'), findsOneWidget);
    handle.dispose();
  });

  testWidgets('bar shrinks on scroll down and returns on scroll up', (tester) async {
    await phone(tester, size: const Size(390, 500));
    expect(shownDestinations(), 3);
    await tester.drag(find.byType(CustomScrollView), const Offset(0, -200));
    await tester.pumpAndSettle();
    expect(shownDestinations(), 1);
    await tester.drag(find.byType(CustomScrollView), const Offset(0, 120));
    await tester.pumpAndSettle();
    expect(shownDestinations(), 3);
  });

  testWidgets('tapping the shrunk bar expands it', (tester) async {
    await phone(tester, size: const Size(390, 500));
    await tester.drag(find.byType(CustomScrollView), const Offset(0, -200));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Apps'));
    await tester.pumpAndSettle();
    expect(shownDestinations(), 3);
  });

  testWidgets('last app can scroll clear of the bar', (tester) async {
    await phone(tester);
    await tester.drag(find.byType(CustomScrollView), const Offset(0, -2000));
    await tester.pumpAndSettle();
    expect(tester.getBottomLeft(find.text(sampleApps.last)).dy, lessThan(tester.getTopLeft(find.byType(FloatingNavBar)).dy));
  });

  testWidgets('long press opens the floating sheet', (tester) async {
    await phone(tester);
    await tester.longPress(find.text('Code Desk'));
    await tester.pumpAndSettle();
    expect(find.text('Desktop app'), findsOneWidget);
  });

  testWidgets('fits a narrow screen with large text', (tester) async {
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    await phone(tester, size: const Size(320, 640));
    expect(tester.takeException(), isNull);
  });

  testWidgets('solid surfaces drop the blur', (tester) async {
    await tester.pumpWidget(const MaterialApp(
      home: SolidSurfaces(solid: true, child: Scaffold(body: FrostedSurface(child: SizedBox(width: 40, height: 40)))),
    ));
    expect(find.byType(BackdropFilter), findsNothing);
  });

  testWidgets('every destination has a label for screen readers', (tester) async {
    final handle = tester.ensureSemantics();
    await phone(tester);
    for (final label in ['Apps', 'Control', 'Dock, coming soon']) {
      expect(find.bySemanticsLabel(label), findsWidgets);
    }
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    handle.dispose();
  });
}
