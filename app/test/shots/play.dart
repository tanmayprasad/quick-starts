// Google Play phone screenshots (1080 x 1920) with invented apps, so nothing personal is shown.
//   flutter test test/shots/play.dart --update-goldens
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

  testWidgets('play screenshots', (tester) async {
    tester.view.physicalSize = const Size(1080, 1920);
    tester.view.devicePixelRatio = 2.75;
    addTearDown(tester.view.reset);
    debugDisableShadows = false;

    Future<void> shot(String name) async {
      await tester.pumpAndSettle();
      await expectLater(find.byType(MaterialApp), matchesGoldenFile('../../../docs/play/screenshots/$name.png'));
    }

    final pc = FakePc()
      ..pinned.addAll(['a0', 'a3', 'a4'])
      ..running.addAll(['a7', 'a8']);
    await tester.pumpWidget(QuickStartsApp(state: await pairedState(pc), themeMode: ThemeMode.dark));
    await shot('1-apps');
    await tester.longPress(find.text('Code Desk').first);
    await shot('2-actions');
    await tester.tapAt(const Offset(20, 20));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('PC'));
    await shot('3-pc');
    debugDisableShadows = true;
  });
}
