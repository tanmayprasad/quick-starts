import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:package_info_plus/package_info_plus.dart';
import 'package:quick_starts/main.dart';
import 'package:quick_starts/screens/about_screen.dart';
import 'package:quick_starts/state.dart';

import 'fakes.dart';

void main() {
  setUp(() => PackageInfo.setMockInitialValues(
      appName: 'Quick Starts', packageName: 'x', version: '1.0.0', buildNumber: '1', buildSignature: ''));

  testWidgets('shows version name and code, and opens privacy', (tester) async {
    await tester.pumpWidget(const MaterialApp(home: AboutScreen()));
    await tester.pumpAndSettle();
    expect(find.text('Version 1.0.0 (1)'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('Privacy'), 200);
    await tester.tap(find.text('Privacy'));
    await tester.pumpAndSettle();
    expect(find.textContaining('no analytics'), findsOneWidget);
  });

  testWidgets('reachable from the pairing screen', (tester) async {
    final state = AppState(storage: MemoryStorage(), discover: (_) async => []);
    await state.load();
    await tester.pumpWidget(QuickStartsApp(state: state));
    await tester.pumpAndSettle();
    await tester.ensureVisible(find.text('About & help'));
    await tester.tap(find.text('About & help'));
    await tester.pumpAndSettle();
    expect(find.text('Get started'), findsOneWidget);
  });

  testWidgets('fits a narrow screen with large text', (tester) async {
    tester.view.physicalSize = const Size(320, 640);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    await tester.pumpWidget(const MaterialApp(home: AboutScreen()));
    await tester.pumpAndSettle();
    await tester.drag(find.byType(ListView), const Offset(0, -2000));
    await tester.pumpAndSettle();
    expect(tester.takeException(), isNull);
  });
}
