import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:quick_starts/main.dart';
import 'package:quick_starts/pc/client.dart';
import 'package:quick_starts/pc/layout.dart';
import 'package:quick_starts/pc/shortcuts.dart';
import 'package:quick_starts/state.dart';

import 'fakes.dart';

void main() {
  Future<(FakePc, AppState, MemoryStorage)> openControl(WidgetTester tester, {PcError? refused}) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final pc = FakePc()..controlError = refused;
    final storage = MemoryStorage();
    final state = await pairedState(pc, storage);
    await tester.pumpWidget(QuickStartsApp(state: state));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Control'));
    await tester.pumpAndSettle();
    return (pc, state, storage);
  }

  /// Settings is a long list that builds what is near the screen; scroll until the control is built and in view.
  Future<void> reveal(WidgetTester tester, Finder finder, {bool up = false}) async {
    if (finder.evaluate().isNotEmpty) {
      await tester.ensureVisible(finder);
      await tester.pumpAndSettle();
    } else {
      await tester.scrollUntilVisible(finder, up ? -200 : 200, scrollable: find.byType(Scrollable).first);
    }
  }

  Offset pad(WidgetTester tester) => tester.getCenter(find.text('Move with one finger'));

  testWidgets('Control opens a connection, and leaving the screen closes it', (tester) async {
    final (pc, _, _) = await openControl(tester);
    expect(pc.channels, hasLength(1));
    expect(find.text('Move with one finger'), findsOneWidget);
    expect(find.text('Soon'), findsOneWidget, reason: 'only Dock is still to come');

    await tester.tap(find.byTooltip('Apps'));
    await tester.pumpAndSettle();
    expect(pc.channels.single.log, contains('closed'));
  });

  testWidgets('when the PC has Control switched off, the screen says where to turn it on', (tester) async {
    final (pc, _, _) = await openControl(tester, refused: PcError(403, 'controlOff', 'Turn on Allow the mouse and keyboard on the PC.'));
    expect(find.textContaining('Control is off on'), findsOneWidget);
    expect(find.textContaining('Allow the mouse and keyboard'), findsOneWidget);
    expect(pc.channels, isEmpty);

    pc.controlError = null;
    await tester.tap(find.text('Try again'));
    await tester.pumpAndSettle();
    expect(pc.channels, hasLength(1));
    expect(find.text('Move with one finger'), findsOneWidget);
  });

  testWidgets('the grid stays inside the screen, clear of its edges', (tester) async {
    await openControl(tester);
    final screen = tester.view.physicalSize.width;
    for (final label in ['Left click', 'Right click', 'Windows']) {
      final box = tester.getRect(find.text(label));
      expect(box.right, lessThanOrEqualTo(screen - 24), reason: '$label runs past the right margin');
    }
  });

  testWidgets('the finer grid from the new PC fits the screen, and a two-row button is still easy to hit', (tester) async {
    tester.view.physicalSize = const Size(360, 780);   // the size of the S25 Ultra's screen in dp
    tester.view.padding = const FakeViewPadding(top: 48, bottom: 34);   // status bar and gesture bar
    tester.view.viewPadding = const FakeViewPadding(top: 48, bottom: 34);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final pc = FakePc()
      ..layout = const ControlLayout([
        LayoutPanel('pad', 0, 0, 5, 8),
        LayoutPanel('scroll', 5, 0, 1, 8),
        LayoutPanel('windows', 0, 8, 6, 2),
        LayoutPanel('left', 0, 10, 3, 2),
        LayoutPanel('right', 3, 10, 3, 2),
        LayoutPanel('keys', 0, 12, 3, 2),
        LayoutPanel('keyboard', 3, 12, 3, 2),
      ], columns: 6, gridRows: 16);
    final state = await pairedState(pc, MemoryStorage());
    await tester.pumpWidget(QuickStartsApp(state: state));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Control'));
    await tester.pumpAndSettle();
    final right = tester.getRect(find.text('Right click'));
    expect(right.right, lessThanOrEqualTo(360 - 24));
    expect(find.descendant(of: find.byType(SingleChildScrollView), matching: find.text('Right click')), findsNothing, reason: 'at normal text the whole grid fits without scrolling');
    expect(tester.getSize(find.ancestor(of: find.text('Left click'), matching: find.byType(GestureDetector)).first).height, greaterThanOrEqualTo(48));
  });

  testWidgets('held sideways, the touchpad is on the left and the other panels fit beside it without scrolling', (tester) async {
    tester.view.physicalSize = const Size(780, 360);
    tester.view.devicePixelRatio = 1;
    tester.view.padding = const FakeViewPadding(top: 24);
    tester.view.viewPadding = const FakeViewPadding(top: 24);
    addTearDown(tester.view.reset);
    final pc = FakePc()
      ..layout = const ControlLayout([
        LayoutPanel('pad', 0, 0, 5, 8),
        LayoutPanel('scroll', 5, 0, 1, 8),
        LayoutPanel('windows', 0, 8, 6, 2),
        LayoutPanel('left', 0, 10, 3, 2),
        LayoutPanel('right', 3, 10, 3, 2),
        LayoutPanel('keys', 0, 12, 3, 2),
        LayoutPanel('keyboard', 3, 12, 3, 2),
      ], columns: 6, gridRows: 16);
    final state = await pairedState(pc, MemoryStorage());
    await tester.pumpWidget(QuickStartsApp(state: state));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Control'));
    await tester.pumpAndSettle();
    expect(find.descendant(of: find.byType(SingleChildScrollView), matching: find.text('Right click')), findsNothing);
    final pad = tester.getRect(find.text('Move with one finger'));
    final right = tester.getRect(find.text('Right click'));
    expect(right.left, greaterThan(pad.right), reason: 'the buttons sit beside the pad');
    for (final label in ['Left click', 'Right click', 'Windows', 'Keyboard']) {
      final r = tester.getRect(find.text(label));
      expect(r.bottom, lessThanOrEqualTo(360), reason: '$label is on the screen');
      expect(r.right, lessThanOrEqualTo(780 - 24), reason: '$label is inside the margin');
    }
  });

  testWidgets('a tap on the pad clicks, and the buttons press and release', (tester) async {
    final (pc, _, _) = await openControl(tester);
    final log = pc.channels.single.log;
    await tester.tapAt(pad(tester));
    expect(log, ['l down', 'l up']);

    log.clear();
    await tester.tap(find.text('Left click'));
    await tester.tap(find.text('Right click'));
    expect(log, ['l down', 'l up', 'r down', 'r up']);
  });

  testWidgets('one finger moves the pointer, and a finger on the edge does nothing', (tester) async {
    final (pc, _, _) = await openControl(tester);
    final log = pc.channels.single.log;
    final gesture = await tester.startGesture(pad(tester));
    await gesture.moveBy(const Offset(30, 0));
    await gesture.moveBy(const Offset(30, 10));
    await gesture.up();
    expect(log.where((l) => l.startsWith('move')), isNotEmpty);

    log.clear();
    final edge = await tester.startGesture(const Offset(8, 400));
    await edge.moveBy(const Offset(60, 0));
    await edge.up();
    expect(log, isEmpty);
  });

  testWidgets('a locked pad does nothing until it is unlocked', (tester) async {
    final (pc, _, _) = await openControl(tester);
    final log = pc.channels.single.log;
    await tester.tap(find.byTooltip('Lock touchpad'));
    await tester.pumpAndSettle();
    expect(find.text('Locked'), findsOneWidget);
    await tester.tapAt(tester.getCenter(find.text('Locked')));
    expect(log, isEmpty);
    await tester.tap(find.text('Left click'));
    expect(log, ['l down', 'l up'], reason: 'the buttons still work');

    await tester.tap(find.byTooltip('Unlock touchpad'));
    await tester.pumpAndSettle();
    log.clear();
    await tester.tapAt(pad(tester));
    expect(log, ['l down', 'l up']);
  });

  testWidgets('the one bar: a shortcut sends its keys together, a key presses once, a held modifier turns the next key into one', (tester) async {
    final (pc, _, _) = await openControl(tester);
    final log = pc.channels.single.log;
    await tester.ensureVisible(find.widgetWithText(ActionChip, 'Paste'));
    await tester.tap(find.widgetWithText(ActionChip, 'Paste'));
    expect(log, ['shortcut Ctrl+V']);

    log.clear();
    await tester.ensureVisible(find.widgetWithText(ActionChip, 'Esc'));
    await tester.tap(find.widgetWithText(ActionChip, 'Esc'));
    expect(log, ['key Esc down', 'key Esc up']);

    log.clear();
    await tester.ensureVisible(find.widgetWithText(FilterChip, 'Ctrl'));
    await tester.tap(find.widgetWithText(FilterChip, 'Ctrl'));
    await tester.pumpAndSettle();
    await tester.ensureVisible(find.widgetWithText(ActionChip, 'Tab'));
    await tester.tap(find.widgetWithText(ActionChip, 'Tab'));
    await tester.pumpAndSettle();
    expect(log, ['shortcut Ctrl+Tab']);

    log.clear();
    await tester.ensureVisible(find.widgetWithText(ActionChip, 'Esc'));
    await tester.tap(find.widgetWithText(ActionChip, 'Esc'));
    expect(log, ['key Esc down', 'key Esc up'], reason: 'the modifier was let go after one key');
  });

  testWidgets('typing on the phone keyboard sends text, Backspace and Enter', (tester) async {
    final (pc, _, _) = await openControl(tester);
    final log = pc.channels.single.log;
    final field = find.byType(TextField);
    await tester.enterText(field, ' hi');
    expect(log, ['text hi']);

    log.clear();
    await tester.enterText(field, '');
    expect(log, ['key Backspace down', 'key Backspace up']);

    log.clear();
    await tester.enterText(field, ' \n');
    expect(log, ['text \n']);

    // A held Ctrl and the letter c from the keyboard is Ctrl+C.
    log.clear();
    await tester.tap(find.widgetWithText(FilterChip, 'Ctrl'));
    await tester.pumpAndSettle();
    await tester.enterText(field, ' c');
    expect(log, ['shortcut Ctrl+C']);
  });

  testWidgets('a lost connection says so and can be reopened', (tester) async {
    final (pc, _, _) = await openControl(tester);
    pc.channels.single.drop();
    await tester.pumpAndSettle();
    expect(find.text('Connection lost'), findsOneWidget);
    await tester.tap(find.text('Reconnect'));
    await tester.pumpAndSettle();
    expect(pc.channels, hasLength(2));
    expect(find.text('Move with one finger'), findsOneWidget);
  });

  testWidgets('the settings are saved, and turning haptics off is one of them', (tester) async {
    final (_, state, storage) = await openControl(tester);
    await tester.tap(find.byTooltip('Settings'));
    await tester.pumpAndSettle();
    expect(find.text('Settings'), findsWidgets);

    final haptics = find.widgetWithText(SwitchListTile, 'Vibrate on the touchpad');
    await reveal(tester, haptics);
    await tester.tap(haptics);
    await tester.pumpAndSettle();
    expect(state.control.haptics.enabled, isFalse);
    expect(storage.prefs, contains('"haptics":{"enabled":false'));
    expect(tester.widget<SegmentedButton<bool>>(find.byType(SegmentedButton<bool>)).onSelectionChanged, isNull, reason: 'nothing to strengthen');
    expect(tester.widget<SwitchListTile>(find.widgetWithText(SwitchListTile, 'Feel scrolling')).onChanged, isNull);
    expect(tester.widget<SwitchListTile>(find.widgetWithText(SwitchListTile, 'Feel touch')).onChanged, isNull);
    expect(tester.widget<OutlinedButton>(find.widgetWithText(OutlinedButton, 'Click')).onPressed, isNull, reason: 'nothing to try while it is off');

    await tester.tap(haptics);
    await tester.pumpAndSettle();
    await tester.tap(find.text('Strong'));
    await tester.pumpAndSettle();
    expect(state.control.haptics.strong, isTrue);

    final palms = find.widgetWithText(SwitchListTile, 'Ignore palms');
    await reveal(tester, palms, up: true);
    await tester.tap(palms);
    await tester.pumpAndSettle();
    expect(state.control.palmRejection, isFalse);

    final again = AppState(storage: storage, discover: (_) async => []);
    await again.load();
    expect(again.control.haptics.strong, isTrue);
    expect(again.control.palmRejection, isFalse);
  });

  testWidgets('the shortcut bar shows what the PC sends, and follows a change made on the PC', (tester) async {
    final (pc, _, _) = await openControl(tester);
    expect(find.widgetWithText(ActionChip, 'Paste'), findsOneWidget);
    expect(find.widgetWithText(ActionChip, 'Task view'), findsOneWidget);
    expect(find.widgetWithText(ActionChip, 'Copy'), findsNothing, reason: 'only what the PC sent, not the built-in list');

    pc
      ..shortcuts = const [Shortcut('Close tab', ['Ctrl', 'W'])]
      ..revision = 'r2';
    await tester.pump(AppState.watchEvery);
    await tester.pumpAndSettle();
    expect(find.widgetWithText(ActionChip, 'Close tab'), findsOneWidget);
    expect(find.widgetWithText(ActionChip, 'Paste'), findsNothing);

    await tester.tap(find.widgetWithText(ActionChip, 'Close tab'));
    expect(pc.channels.single.log.last, 'shortcut Ctrl+W');
  });

  testWidgets('an older PC gets the usual bar, and a bar switched all off leaves only the keyboard button', (tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final pc = FakePc()..shortcuts = null;
    await tester.pumpWidget(QuickStartsApp(state: await pairedState(pc)));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Control'));
    await tester.pumpAndSettle();
    expect(find.widgetWithText(ActionChip, 'Copy'), findsOneWidget);
    expect(find.widgetWithText(ActionChip, 'Esc'), findsOneWidget);

    // Everything switched off on the PC: no bar at all, only the keyboard button.
    pc
      ..shortcuts = const []
      ..revision = 'r2';
    await tester.pump(AppState.watchEvery);
    await tester.pumpAndSettle();
    expect(find.byType(ActionChip), findsNothing);
    expect(find.byType(FilterChip), findsNothing);
    expect(find.textContaining('No shortcuts'), findsNothing, reason: 'nothing visible, not even a note');
    expect(find.byTooltip('Show keyboard'), findsOneWidget, reason: 'the keyboard button is always there');
  });

  testWidgets('shortcuts cannot be edited on the phone: the settings only say where', (tester) async {
    await openControl(tester);
    await tester.tap(find.byTooltip('Settings'));
    await tester.pumpAndSettle();
    final note = find.text('The key bar is set on the PC');
    await reveal(tester, note);
    expect(note, findsOneWidget);
    expect(find.text('Add shortcut'), findsNothing);
    expect(find.byTooltip('Delete Paste'), findsNothing);
  });

  testWidgets('the grid puts the pad on top, then the Windows bar, the clicks, and the key bar beside the keyboard pill', (tester) async {
    await openControl(tester);
    double top(Finder f) => tester.getTopLeft(f).dy;
    final paste = find.widgetWithText(ActionChip, 'Paste');
    final esc = find.widgetWithText(ActionChip, 'Esc');
    await tester.ensureVisible(paste);
    await tester.pumpAndSettle();
    expect(top(paste), top(esc), reason: 'keys and shortcuts are in the same one row');
    final keyboard = find.byTooltip('Show keyboard');
    expect(tester.getCenter(keyboard).dy, closeTo(tester.getCenter(paste).dy, 12), reason: 'the keyboard pill is in the key bar row');
    expect(tester.getCenter(keyboard).dx, greaterThan(tester.getCenter(paste).dx), reason: 'to its right');
    expect(tester.getSize(keyboard).width, greaterThan(120), reason: 'a big pill, two columns wide');
    expect(find.text('Keyboard'), findsOneWidget);
    expect(top(find.text('Left click')), lessThan(top(paste)), reason: 'the bar is under the clicks');

    final pad = tester.getRect(find.text('Move with one finger'));
    final windows = tester.getRect(find.text('Windows'));
    expect(windows.top, greaterThan(pad.bottom), reason: 'the Windows bar is below the pad');
    expect(windows.bottom, lessThan(top(find.text('Left click'))));
    expect(find.text('Scroll'), findsOneWidget, reason: 'the scroll bar is its own panel, beside the pad');
    expect(find.byTooltip('Settings'), findsOneWidget);
    expect(find.byTooltip('Lock touchpad'), findsOneWidget);
  });

  testWidgets('the screen follows the layout from the PC: a panel left out is gone, and the pad stays', (tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final pc = FakePc()
      ..layout = const ControlLayout([
        LayoutPanel('pad', 0, 0, 4, 6),
        LayoutPanel('keyboard', 0, 6, 4, 1),
      ]);
    final state = await pairedState(pc, MemoryStorage());
    await tester.pumpWidget(QuickStartsApp(state: state));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Control'));
    await tester.pumpAndSettle();
    expect(find.text('Move with one finger'), findsOneWidget);
    expect(find.text('Windows'), findsNothing);
    expect(find.text('Scroll'), findsNothing);
    expect(find.text('Left click'), findsNothing);
    expect(find.widgetWithText(ActionChip, 'Paste'), findsNothing, reason: 'no Key bar panel, so no key bar');
    expect(find.byTooltip('Show keyboard'), findsOneWidget, reason: 'the keyboard pill is on the grid');
  });

  testWidgets('with no Keyboard panel the key bar keeps a small keyboard button, so the keyboard can always be opened', (tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final pc = FakePc()..layout = const ControlLayout([LayoutPanel('pad', 0, 0, 4, 5), LayoutPanel('keys', 0, 5, 4, 1)]);
    final state = await pairedState(pc, MemoryStorage());
    await tester.pumpWidget(QuickStartsApp(state: state));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Control'));
    await tester.pumpAndSettle();
    expect(find.byTooltip('Show keyboard'), findsOneWidget);
    expect(find.text('Keyboard'), findsNothing, reason: 'no pill, only the round button');
  });

  testWidgets('an older PC that sends no layout gets the original screen', (tester) async {
    tester.view.physicalSize = const Size(390, 844);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final pc = FakePc()..layout = null;
    final state = await pairedState(pc, MemoryStorage());
    await tester.pumpWidget(QuickStartsApp(state: state));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Control'));
    await tester.pumpAndSettle();
    expect(find.text('Windows'), findsOneWidget);
    expect(find.text('Scroll'), findsOneWidget);
    expect(find.text('Left click'), findsOneWidget);
    expect(find.byTooltip('Show keyboard'), findsOneWidget);
  });

  testWidgets('with the keyboard up the PC header gives way and the bar stays in view just above it', (tester) async {
    await openControl(tester);
    expect(find.text('Sample PC'), findsOneWidget);
    await tester.tap(find.byTooltip('Show keyboard'));
    await tester.pumpAndSettle();
    tester.view.viewInsets = const FakeViewPadding(bottom: 340);
    addTearDown(tester.view.resetViewInsets);
    await tester.pumpAndSettle();

    expect(find.text('Sample PC'), findsNothing, reason: 'room is kept for the pad');
    final keyboardTop = 844.0 - 340;
    for (final chip in ['Paste', 'Esc']) {
      final bottom = tester.getBottomLeft(find.widgetWithText(ActionChip, chip)).dy;
      expect(bottom, lessThanOrEqualTo(keyboardTop), reason: '$chip is above the keyboard');
    }
    expect(tester.getBottomLeft(find.byTooltip('Hide keyboard')).dy, lessThanOrEqualTo(keyboardTop), reason: 'and so is the keyboard button');
    expect(tester.getSize(find.text('Move with one finger')).height, greaterThan(0), reason: 'the pad is still there');
    expect(find.byTooltip('Apps'), findsNothing, reason: 'the pill gives way to the keyboard instead of sitting on the bar');
    expect(tester.takeException(), isNull);

    // And it comes back, with the bar clear of it, when the keyboard goes.
    tester.view.resetViewInsets();
    await tester.pumpAndSettle();
    expect(find.byTooltip('Apps'), findsOneWidget);
    final pillTop = tester.getTopLeft(find.byTooltip('Apps')).dy;
    expect(tester.getBottomLeft(find.byTooltip('Hide keyboard')).dy, lessThanOrEqualTo(pillTop), reason: 'the bar is above the pill');
  });

  testWidgets('the Windows bar steps through windows like Alt and Tab, and lifting the finger picks one', (tester) async {
    final (pc, _, _) = await openControl(tester);
    final log = pc.channels.single.log;
    final bar = tester.getCenter(find.text('Windows'));
    final gesture = await tester.startGesture(bar);
    await gesture.moveBy(const Offset(30, 0));
    await gesture.moveBy(const Offset(40, 0));
    await gesture.moveBy(const Offset(40, 0));
    expect(log.first, 'key Alt down', reason: 'Alt is held only once a step is made');
    expect(log.where((l) => l == 'key Tab down').length, greaterThanOrEqualTo(2));
    expect(log, isNot(contains('key Alt up')), reason: 'still held while the finger is down');
    await gesture.up();
    expect(log.last, 'key Alt up');

    log.clear();
    await tester.tapAt(bar);   // a tap on the bar does nothing
    expect(log, isEmpty);

    // Sliding left goes back.
    final back = await tester.startGesture(bar);
    await back.moveBy(const Offset(-80, 0));
    await back.up();
    expect(log, contains('key Shift down'));
  });

  testWidgets('Alt is let go if the screen is left while the finger is still on the Windows bar', (tester) async {
    final (pc, _, _) = await openControl(tester);
    final log = pc.channels.single.log;
    final gesture = await tester.startGesture(tester.getCenter(find.text('Windows')));
    await gesture.moveBy(const Offset(120, 0));
    expect(log, contains('key Alt down'));
    await tester.pumpWidget(const SizedBox());   // the whole screen goes away
    expect(log, contains('key Alt up'));
    expect(log.indexOf('key Alt up'), lessThan(log.indexOf('closed')), reason: 'let go before the connection is closed');
  });

  testWidgets('the Windows bar sensitivity is a setting; where the bar goes is set on the PC', (tester) async {
    final (_, state, _) = await openControl(tester);
    expect(find.text('Windows'), findsOneWidget);
    await tester.tap(find.byTooltip('Settings'));
    await tester.pumpAndSettle();
    final sensitivity = find.text('Windows bar sensitivity');
    await reveal(tester, sensitivity);
    expect(state.control.windowStep, 48);
    final slider = find.descendant(of: find.widgetWithText(ListTile, 'Windows bar sensitivity'), matching: find.byType(Slider));
    await tester.ensureVisible(slider);
    await tester.pumpAndSettle();
    await tester.drag(slider, const Offset(300, 0));
    await tester.pumpAndSettle();
    expect(state.control.windowSensitivity, greaterThan(1));
    expect(state.control.windowStep, lessThan(48), reason: 'faster means a shorter step');

    await reveal(tester, find.text('The Windows bar is placed on the PC'), up: true);
    expect(find.text('The Windows bar is placed on the PC'), findsOneWidget, reason: 'where the bar goes is set on the PC now');
    expect(find.widgetWithText(SwitchListTile, 'Windows bar'), findsNothing);
  });

  testWidgets('the settings are in the menu and found by search', (tester) async {
    final (_, _, _) = await openControl(tester);
    await tester.tap(find.byTooltip('Apps'));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('PC options'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Settings'));
    await tester.pumpAndSettle();
    expect(find.text('Pointer speed'), findsOneWidget);
    await tester.pageBack();
    await tester.pumpAndSettle();

    await tester.tap(find.byTooltip('Search apps and options'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextField), 'vibrat');
    await tester.pumpAndSettle();
    expect(find.text('Options · 1'), findsOneWidget);
    expect(find.text('App option'), findsOneWidget);
  });

  testWidgets('the phone keyboard stays open when it shrinks the screen', (tester) async {
    await openControl(tester);
    await tester.tap(find.byTooltip('Show keyboard'));
    await tester.pumpAndSettle();
    expect(tester.testTextInput.isVisible, isTrue);

    // The keyboard takes most of the height, which changes the layout of the controls under the pad.
    tester.view.viewInsets = const FakeViewPadding(bottom: 420);
    addTearDown(tester.view.resetViewInsets);
    await tester.pumpAndSettle();
    expect(tester.testTextInput.isVisible, isTrue, reason: 'the field kept its focus through the layout change');
    expect(find.byTooltip('Hide keyboard'), findsOneWidget);
  });
}
