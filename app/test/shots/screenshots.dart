// Renders screens to PNG for a visual check:  flutter test test/shots/screenshots.dart --update-goldens
import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quick_starts/main.dart';

import '../fakes.dart';

Future<void> _font(String family, List<String> files) async {
  final dir = '${Platform.environment['FLUTTER_ROOT']}/bin/cache/artifacts/material_fonts';
  final loader = FontLoader(family);
  for (final f in files) {
    loader.addFont(Future.value(ByteData.sublistView(File('$dir/$f').readAsBytesSync())));
  }
  await loader.load();
}

void main() {
  setUpAll(() async {
    await _font('Roboto', ['roboto-regular.ttf', 'roboto-medium.ttf', 'roboto-bold.ttf']);
    await _font('MaterialIcons', ['materialicons-regular.otf']);
  });

  for (final mode in [ThemeMode.dark, ThemeMode.light]) {
    testWidgets('screens ${mode.name}', (tester) async {
      tester.view.physicalSize = const Size(780, 1688);
      tester.view.devicePixelRatio = 2;
      addTearDown(tester.view.reset);
      debugDisableShadows = false;

      Future<void> shot(String name) async {
        await tester.pumpAndSettle();
        await expectLater(find.byType(MaterialApp), matchesGoldenFile('out/${name}_${mode.name}.png'));
      }

      await tester.pumpWidget(QuickStartsApp(state: await pairedState(), themeMode: mode));
      await shot('drawer');
      await tester.longPress(find.text('Code Desk'));
      await shot('sheet');
      await tester.tapAt(const Offset(20, 20));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Atlas Browser'));
      await tester.drag(find.byType(CustomScrollView), const Offset(0, -40));
      await shot('snack_shrunk');
      tester.view.physicalSize = const Size(780, 1240);
      tester.state<ScaffoldMessengerState>(find.byType(ScaffoldMessenger)).removeCurrentSnackBar();
      await tester.drag(find.byType(CustomScrollView), const Offset(0, 400));
      await shot('under_bar');
      debugDisableShadows = true;
    });
  }
}
