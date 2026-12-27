import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quick_starts/main.dart';
import 'package:quick_starts/pc/client.dart';
import 'package:quick_starts/pc/network.dart';
import 'package:quick_starts/state.dart';

import 'fakes.dart';

void main() {
  test('pairing code parses, and other text is rejected', () {
    final text = jsonEncode({'v': 1, 'id': 'x', 'name': 'PC', 'hosts': ['10.0.0.2'], 'port': 8770, 'pin': 'AA', 'secret': 's', 'mac': []});
    expect(PairingCode.tryParse(text)?.port, 8770);
    for (final bad in ['', 'https://example.com', '{}', '{"v":2}', text.replaceAll('["10.0.0.2"]', '[]')]) {
      expect(PairingCode.tryParse(bad), isNull, reason: bad);
    }
  });

  test('magic packet is six FF then the address sixteen times', () {
    final packet = magicPacket('00:11:22:33:44:55')!;
    expect(packet.length, 102);
    expect(packet.sublist(0, 6), everyElement(0xFF));
    expect(packet.sublist(96), [0x00, 0x11, 0x22, 0x33, 0x44, 0x55]);
    expect(magicPacket('00:11:22'), isNull);
    expect(magicPacket('zz:11:22:33:44:55'), isNull);
  });

  test('finds the PC again at a new address and remembers it', () async {
    final storage = MemoryStorage();
    final state = await pairedState(FakePc()..onlyHost = '10.0.0.9', storage, ['10.0.0.9']);
    expect(state.link, PcLink.online);
    expect(PairedPc.fromJson(jsonDecode(storage.value!) as Map<String, dynamic>).hosts.first, '10.0.0.9');
  });

  test('a phone removed on the PC forgets the pairing', () async {
    final storage = MemoryStorage();
    final state = await pairedState(FakePc()..removed = true, storage);
    expect(state.link, PcLink.unpaired);
    expect(storage.value, isNull);
    expect(state.notice, contains('removed'));
  });

  test('a saved pairing is restored', () async {
    final storage = MemoryStorage()..value = jsonEncode(samplePc.toJson());
    final state = AppState(storage: storage, connector: (_, host) => FakeApi(FakePc(), host), discover: (_) async => []);
    await state.load();
    expect(state.link, PcLink.online);
    expect(state.apps, hasLength(sampleApps.length));
  });

  Future<void> show(WidgetTester tester, AppState state) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(QuickStartsApp(state: state));
    await tester.pumpAndSettle();
  }

  Future<void> openMenu(WidgetTester tester) async {
    await tester.tap(find.byTooltip('PC options'));
    await tester.pumpAndSettle();
  }

  testWidgets('unpaired phone offers to scan', (tester) async {
    final state = AppState(storage: MemoryStorage(), discover: (_) async => []);
    await state.load();
    await show(tester, state);
    expect(find.text('Scan code'), findsOneWidget);
    await tester.tap(find.text('Paste code instead'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextField), 'nonsense');
    await tester.tap(find.widgetWithText(FilledButton, 'Pair'));
    await tester.pumpAndSettle();
    expect(find.text('That is not a Quick Starts pairing code.'), findsOneWidget);
  });

  testWidgets('offline PC offers wake and retry, and recovers', (tester) async {
    final pc = FakePc()..reachable = false;
    await show(tester, await pairedState(pc));
    expect(find.text('Sample PC is offline'), findsOneWidget);
    expect(find.text('Wake PC'), findsOneWidget);
    pc.reachable = true;
    await tester.tap(find.text('Try again'));
    await tester.pumpAndSettle();
    expect(find.text('Atlas Browser'), findsOneWidget);
  });

  testWidgets('tap starts an app and marks it open', (tester) async {
    final pc = FakePc();
    await show(tester, await pairedState(pc));
    await tester.tap(find.text('Code Desk'));
    await tester.pumpAndSettle();
    expect(pc.calls, ['start a3']);
    expect(find.byIcon(Icons.circle), findsNWidgets(2), reason: 'in Open and in All apps');
    expect(find.bySemanticsLabel(RegExp(r'Code Desk\nOpen')), findsNWidgets(2), reason: 'screen readers hear it is open');
  });

  testWidgets('force close only after confirmation', (tester) async {
    final pc = FakePc()
      ..running.add('a3')
      ..closeResult = 'stillOpen';
    await show(tester, await pairedState(pc));
    await tester.longPress(find.text('Code Desk').first);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Close'));
    await tester.pumpAndSettle();
    expect(find.textContaining('unsaved work'), findsOneWidget);
    expect(pc.calls, ['close a3 force=false']);

    await tester.tap(find.text('Force close'));
    await tester.pumpAndSettle();
    expect(pc.calls, hasLength(1), reason: 'the dialog must be confirmed first');
    await tester.tap(find.widgetWithText(FilledButton, 'Force close'));
    await tester.pumpAndSettle();
    expect(pc.calls.last, 'close a3 force=true');
    expect(pc.running, isEmpty);
  });

  testWidgets('pinned apps appear in their own row', (tester) async {
    final pc = FakePc();
    await show(tester, await pairedState(pc));
    expect(find.text('Pinned'), findsNothing);
    await tester.longPress(find.text('Code Desk'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Pin to top'));
    await tester.pumpAndSettle();
    expect(find.text('Pinned'), findsOneWidget);
    expect(find.text('Code Desk'), findsNWidgets(2));
  });

  testWidgets('open apps get a section below pinned, without repeating pinned ones', (tester) async {
    final pc = FakePc();
    await show(tester, await pairedState(pc));
    expect(find.text('Open'), findsNothing);

    pc.pinned.add('a3'); // Code Desk
    pc.running.addAll(['a3', 'a7', 'a5']); // also Gale Chat and Ember Games
    await openMenu(tester);
    await tester.tap(find.text('Reconnect'));
    await tester.pumpAndSettle();

    double top(String text) => tester.getTopLeft(find.text(text).first).dy;
    expect(top('Pinned'), lessThan(top('Open')));
    expect(top('Open'), lessThan(top('All apps')));
    expect(find.text('Code Desk'), findsNWidgets(2), reason: 'Pinned and All apps only');
    expect(find.text('Gale Chat'), findsNWidgets(2), reason: 'Open and All apps');
    // A to Z within the section.
    expect(tester.getTopLeft(find.text('Ember Games').first).dx, lessThan(tester.getTopLeft(find.text('Gale Chat').first).dx));
  });

  testWidgets('search starts the chosen app', (tester) async {
    final pc = FakePc();
    await show(tester, await pairedState(pc));
    await tester.tap(find.byTooltip('Search apps and options'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextField), 'wren');
    await tester.pumpAndSettle();
    expect(find.text('Atlas Browser'), findsNothing, reason: 'the grid is filtered in place, under the field');
    await tester.tap(find.text('Wren Timer'));
    await tester.pumpAndSettle();
    expect(pc.calls, ['start a23']);
  });

  testWidgets('search also finds options, and one that ends something still asks first', (tester) async {
    final pc = FakePc();
    await show(tester, await pairedState(pc));
    await tester.tap(find.byTooltip('Search apps and options'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextField), 'shut');
    await tester.pumpAndSettle();
    expect(find.text('Options · 1'), findsOneWidget);
    await tester.tap(find.text('Shut down'));
    await tester.pumpAndSettle();
    expect(find.text('Shut down Sample PC?'), findsOneWidget);
    expect(pc.calls, isEmpty);

    await tester.tap(find.text('Cancel'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextField), 'sort');
    await tester.pumpAndSettle();
    await tester.tap(find.text('Sort by recently used'));
    await tester.pumpAndSettle();
    expect(find.text('Recent'), findsOneWidget, reason: 'the sort button now says so');

    await tester.enterText(find.byType(TextField), 'zzzz');
    await tester.pumpAndSettle();
    expect(find.text('No apps or options match'), findsOneWidget);
  });

  testWidgets('chips filter the drawer, show counts and hide empty ones', (tester) async {
    final pc = FakePc()..pinned.add('a3');
    await show(tester, await pairedState(pc));
    expect(find.text('Games · 1'), findsOneWidget);
    expect(find.text('Office · 0'), findsNothing, reason: 'a category with nothing in it has no chip');
    await tester.ensureVisible(find.text('Games · 1'));
    await tester.tap(find.text('Games · 1'));
    await tester.pumpAndSettle();
    expect(find.text('Ember Games'), findsOneWidget);
    expect(find.text('Atlas Browser'), findsNothing);
    expect(find.text('Pinned'), findsNothing, reason: 'a filter shows one list');
    expect(find.text('1 app'), findsOneWidget);

    await tester.ensureVisible(find.text('All · 24'));
    await tester.tap(find.text('All · 24'));
    await tester.pumpAndSettle();
    expect(find.text('Atlas Browser'), findsOneWidget);
  });

  testWidgets('type and sort live in one menu, are remembered, and can be reset', (tester) async {
    final storage = MemoryStorage();
    final state = await pairedState(FakePc(), storage);
    await show(tester, state);
    await tester.tap(find.byTooltip('Sort and filter'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Store apps'));
    await tester.pumpAndSettle();
    expect(state.typeFilter, 'store');
    await tester.tap(find.text('Recently used'));
    await tester.pumpAndSettle();
    expect(state.sort.name, 'recent');
    await tester.tap(find.text('Reset'));
    await tester.pumpAndSettle();
    expect(state.typeFilter, 'any');
    expect(state.sort.name, 'az');

    await state.setView(type: 'store');
    expect(storage.prefs, contains('"type":"store"'), reason: 'remembered for next time');
    final again = AppState(storage: storage, discover: (_) async => []);
    await again.load();
    expect(again.typeFilter, 'store');
  });

  testWidgets('paused PC says so', (tester) async {
    await show(tester, await pairedState(FakePc()..paused = true));
    expect(find.text('Remote control is paused'), findsOneWidget);
  });

  testWidgets('an app with a plugin asks first, and confirms what restarts it', (tester) async {
    final pc = FakePc()..withPanel.add('a3');
    await show(tester, await pairedState(pc));
    await tester.tap(find.text('Code Desk'));
    await tester.pumpAndSettle();
    expect(find.text('Choose an account'), findsOneWidget);
    expect(pc.calls, isEmpty, reason: 'nothing starts before a choice');

    await tester.tap(find.text('Second'));
    await tester.pumpAndSettle();
    expect(find.text('It will restart.'), findsOneWidget);
    await tester.tap(find.text('Cancel'));
    await tester.pumpAndSettle();
    expect(pc.calls, isEmpty);

    await tester.tap(find.text('Code Desk'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Second'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Continue'));
    await tester.pumpAndSettle();
    expect(pc.calls, ['act a3 2']);
  });

  testWidgets('a newer panel part shows the fallback text', (tester) async {
    final pc = FakePc()
      ..withPanel.add('a3')
      ..panel = const Panel(title: 'Choose', fallback: 'Update to use this.', items: [PanelItem(type: 'slider', id: 's')]);
    await show(tester, await pairedState(pc));
    await tester.tap(find.text('Code Desk'));
    await tester.pumpAndSettle();
    expect(find.text('Update to use this.'), findsOneWidget);
  });

  testWidgets('an app running in the tray is listed under Open, marked as in the tray', (tester) async {
    final pc = FakePc();
    await show(tester, await pairedState(pc));
    pc.background.add('a3'); // Code Desk: a program with no window
    pc.running.add('a7'); // Gale Chat: open with a window
    await tester.pump(AppState.watchEvery);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Open · 2'));
    await tester.pumpAndSettle();
    expect(find.text('Code Desk'), findsOneWidget);
    expect(find.text('Gale Chat'), findsOneWidget);
    expect(find.text('In the tray. Tap to open it'), findsOneWidget);
    expect(find.text('Tap to switch to it'), findsOneWidget);
  });

  testWidgets('sorted by recently used, pinned and open apps do not sit above the list', (tester) async {
    final pc = FakePc()
      ..pinned.add('a3') // Code Desk, never used
      ..running.add('a5') // Ember Games, open, never used
      ..lastUsed['a7'] = DateTime.now().millisecondsSinceEpoch ~/ 1000; // Gale Chat was used
    await show(tester, await pairedState(pc));
    await tester.tap(find.byTooltip('Sort and filter'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Recently used'));
    await tester.pumpAndSettle();
    await tester.tapAt(const Offset(5, 5)); // close the sheet
    await tester.pumpAndSettle();
    expect(find.text('Pinned'), findsNothing);
    expect(find.text('Open'), findsNothing);
    // Reading order in the grid: row first, then left to right.
    double top(String text) {
      final p = tester.getTopLeft(find.text(text).first);
      return p.dy * 1000 + p.dx;
    }
    expect(top('Gale Chat'), lessThan(top('Code Desk')), reason: 'the app that was used is first');
    expect(top('Gale Chat'), lessThan(top('Atlas Browser')));
    expect(top('Atlas Browser'), lessThan(top('Code Desk')), reason: 'the rest are A to Z, pinned or not');
  });

  testWidgets('sorted by recently added, the newest app is first', (tester) async {
    final pc = FakePc()
      ..added['a10'] = 100 // Jade Sheets
      ..added['a5'] = 200; // Ember Games
    await show(tester, await pairedState(pc));
    await tester.tap(find.byTooltip('Sort and filter'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Recently added'));
    await tester.pumpAndSettle();
    await tester.tapAt(const Offset(5, 5));
    await tester.pumpAndSettle();
    // Reading order in the grid: row first, then left to right.
    double top(String text) {
      final p = tester.getTopLeft(find.text(text).first);
      return p.dy * 1000 + p.dx;
    }
    expect(top('Ember Games'), lessThan(top('Jade Sheets')));
    expect(top('Jade Sheets'), lessThan(top('Atlas Browser')));
    expect(find.text('Newest'), findsOneWidget, reason: 'the button names the order');
  });

  testWidgets('an app opened on the PC appears under Open by itself, only while the app is on screen', (tester) async {
    final pc = FakePc();
    await show(tester, await pairedState(pc));
    expect(find.text('Open'), findsNothing);

    pc.running.add('a3');
    await tester.pump(AppState.watchEvery);
    await tester.pumpAndSettle();
    expect(find.text('Open'), findsOneWidget);

    pc.running.clear();
    await tester.pump(AppState.watchEvery);
    await tester.pumpAndSettle();
    expect(find.text('Open'), findsNothing);

    for (final state in [AppLifecycleState.inactive, AppLifecycleState.hidden, AppLifecycleState.paused]) {
      tester.binding.handleAppLifecycleStateChanged(state);
    }
    final before = pc.checks;
    await tester.pump(AppState.watchEvery * 4);
    expect(pc.checks, before, reason: 'nothing is asked in the background');

    for (final state in [AppLifecycleState.hidden, AppLifecycleState.inactive, AppLifecycleState.resumed]) {
      tester.binding.handleAppLifecycleStateChanged(state);
    }
    await tester.pump(AppState.watchEvery);
    await tester.pumpAndSettle();
    expect(pc.checks, greaterThan(before));
  });

  const work = PcGroup(id: 'g1', name: 'Work', appIds: ['a3', 'a7']);

  testWidgets('a group starts with one tap, and closes from its sheet', (tester) async {
    final pc = FakePc()..groups.add(work);
    await show(tester, await pairedState(pc));
    await tester.tap(find.text('Work'));
    await tester.pumpAndSettle();
    expect(pc.calls, ['group g1 close=false']);
    expect(find.text('Work started.'), findsOneWidget);

    await tester.longPress(find.text('Work'));
    await tester.pumpAndSettle();
    expect(find.text('Code Desk (open), Gale Chat (open)'), findsOneWidget);
    await tester.tap(find.text('Close all'));
    await tester.pumpAndSettle();
    expect(pc.calls.last, 'group g1 close=true');
  });

  testWidgets('what did not work in a group is listed', (tester) async {
    final pc = FakePc()
      ..groups.add(work)
      ..groupResults = const [GroupResult(name: 'Code Desk', result: 'started'), GroupResult(name: 'Gale Chat', result: 'failed')];
    await show(tester, await pairedState(pc));
    await tester.tap(find.text('Work'));
    await tester.pumpAndSettle();
    expect(find.text('Did not work'), findsOneWidget);
    expect(find.text('Started'), findsOneWidget);
  });

  testWidgets('something made on the PC appears by itself', (tester) async {
    final pc = FakePc();
    await show(tester, await pairedState(pc));
    expect(find.text('Work'), findsNothing);
    pc
      ..groups.add(work)
      ..revision = 'r2';
    await tester.pump(AppState.watchEvery);
    await tester.pumpAndSettle();
    expect(find.text('Work'), findsOneWidget);
  });

  testWidgets('the Open filter lists open apps, switches to one and closes it', (tester) async {
    final pc = FakePc()
      ..running.addAll(['a3', 'a7'])
      ..withPanel.add('a3');
    await show(tester, await pairedState(pc));
    await tester.ensureVisible(find.text('Open · 2'));
    await tester.tap(find.text('Open · 2'));
    await tester.pumpAndSettle();
    expect(find.text('Code Desk'), findsOneWidget);
    expect(find.text('Atlas Browser'), findsNothing);

    await tester.tap(find.text('Code Desk'));
    await tester.pumpAndSettle();
    expect(pc.calls, ['start a3'], reason: 'straight to its window, without the plugin asking');

    await tester.tap(find.byTooltip('Close Code Desk'));
    await tester.pumpAndSettle();
    expect(pc.calls.last, 'close a3 force=false');
    expect(find.text('Code Desk'), findsNothing);

    await tester.drag(find.text('Gale Chat'), const Offset(-500, 0));
    await tester.pumpAndSettle();
    expect(pc.calls.last, 'close a7 force=false');
    expect(find.text('Nothing is open'), findsOneWidget);
  });

  testWidgets('restart and shut down wait for confirmation', (tester) async {
    final pc = FakePc();
    await show(tester, await pairedState(pc));
    await openMenu(tester);

    await tester.tap(find.text('Shut down'));
    await tester.pumpAndSettle();
    expect(find.text('Shut down Sample PC?'), findsOneWidget);
    await tester.tap(find.text('Cancel'));
    await tester.pumpAndSettle();
    expect(pc.calls, isEmpty);

    await openMenu(tester);
    await tester.tap(find.text('Restart'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Restart'));
    await tester.pumpAndSettle();
    expect(pc.calls, ['power restart']);
  });

  testWidgets('signed out PC says so', (tester) async {
    await show(tester, await pairedState(FakePc()..sessionState = 'signedOut'));
    expect(find.text('Nobody is signed in'), findsOneWidget);
  });
}
