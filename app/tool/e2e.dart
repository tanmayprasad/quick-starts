// End-to-end check of the phone's client against the running PC service.
// Usage: dart run tool/e2e.dart <file with the pairing code JSON> [--actions]   (scripts/e2e.ps1 does this)
// --actions also starts and closes Calculator and Character Map, skipping one that is already open.
// Prints counts only, never app names.
import 'dart:convert';
import 'dart:io';

import 'package:quick_starts/pc/client.dart';

Future<void> main(List<String> args) async {
  final code = PairingCode.tryParse(File(args.first).readAsStringSync())!;
  final clock = Stopwatch()..start();
  final pc = await PinnedClient.pair(code, 'e2e check');
  stdout.writeln('PAIR    ok in ${clock.elapsedMilliseconds} ms');

  final client = PinnedClient(host: pc.hosts.first, port: pc.port, pin: pc.pin, token: pc.token);
  stdout.writeln('STATUS  ${await client.session()}');
  clock.reset();
  final apps = await client.apps();
  stdout.writeln('APPS    ${apps.length} in ${clock.elapsedMilliseconds} ms, ${apps.where((a) => a.iconHash.isNotEmpty).length} with icons');
  final png = await client.icon(apps.first.id);
  stdout.writeln('ICON    ${png.length} bytes, PNG: ${png.length > 8 && png[1] == 0x50 && png[2] == 0x4E}');
  clock.reset();
  await Future.wait([for (final a in apps.where((a) => a.iconHash.isNotEmpty)) client.icon(a.id)]);
  stdout.writeln('ICONS   all fetched in ${clock.elapsedMilliseconds} ms');

  clock.reset();
  final (open, revision) = await client.running();
  stdout.writeln('RUNNING ${open.length} apps open in ${clock.elapsedMilliseconds} ms; Steam: ${apps.any((a) => a.name == 'Steam' && open.contains(a.id))}');
  // Open with a window, and running with none (the tray): which of this PC's own apps are in each.
  final (windowed, tray, _) = await client.activity();
  final names = {for (final a in apps) a.id: a.name};
  stdout.writeln('ACTIVITY ${windowed.length} with a window, ${tray.length} in the tray: ${tray.map((id) => names[id]).join(', ')}');
  final dated = apps.where((a) => a.lastUsed > 0).length, added = apps.where((a) => a.added > 0).length;
  stdout.writeln('DATES   $dated apps with a last-used time, $added with an added date');
  if (windowed.any(tray.contains)) {
    stdout.writeln('ACTIVITY an app is both open and in the tray: FAILED');
    exitCode = 1;
  }
  stdout.writeln('GROUPS  ${(await client.groups()).length} at first, revision sent: ${revision != null}');
  // Only the refusal: the real actions would lock or turn off this PC.
  try {
    await client.power('sleep');
    stdout.writeln('POWER   unknown action: NOT REFUSED');
    exitCode = 1;
  } on PcError catch (e) {
    stdout.writeln('POWER   unknown action refused: ${e.status}');
  }
  // Control is off until the user turns it on: the phone must be told so, and told it is not a fault.
  if (!args.contains('--control')) {
    try {
      (await client.openControl()).close();
      stdout.writeln('CONTROL off by default: NOT REFUSED');
      exitCode = 1;
    } on PcError catch (e) {
      stdout.writeln('CONTROL off by default, refused: ${e.status} ${e.code}');
      if (e.code != 'controlOff') exitCode = 1;
    }
  } else {
    // Moves the real pointer a few pixels and clicks nothing; scripts/e2e.ps1 -Control puts the pointer back.
    clock.reset();
    final channel = await client.openControl();
    stdout.writeln('CONTROL connected in ${clock.elapsedMilliseconds} ms');
    channel.move(12, 0);
    await Future<void>.delayed(const Duration(milliseconds: 150));
    channel.close();
    await channel.done;
    stdout.writeln('CONTROL closed');
  }

  final extended = apps.where((a) => a.hasPanel).toList();
  if (Platform.environment['QS_STEAM_DIR'] != null && extended.isNotEmpty) {
    clock.reset();
    // Only reads: choosing would start the real Steam.
    final panel = await client.panel(extended.first.id);
    stdout.writeln('PLUGIN  ${extended.length} apps with a panel; ${panel.items.length} choices in ${clock.elapsedMilliseconds} ms');
    if (panel.items.length != 2) exitCode = 1;
    try {
      await client.act(extended.first.id, 'not-offered');
      stdout.writeln('PLUGIN  unknown choice: NOT REFUSED');
      exitCode = 1;
    } on PcError catch (e) {
      stdout.writeln('PLUGIN  unknown choice refused: ${e.status}');
    }
  }

  if (args.contains('--actions')) {
    Future<PcApp?> find(String name) async => (await client.apps()).where((a) => a.name == name).firstOrNull;
    final opened = <PcApp>[];
    for (final name in ['Calculator', 'Character Map']) {
      final app = await find(name);
      if (app == null || app.running) {
        stdout.writeln('ACTION  $name: skipped (${app == null ? 'not listed' : 'already open'})');
        continue;
      }
      final started = await client.start(app.id);
      var open = false;
      for (var i = 0; i < 20 && !open; i++) {
        await Future<void>.delayed(const Duration(milliseconds: 250));
        open = (await find(name))!.running;
      }
      stdout.writeln('START   $name: $started, seen open: $open');
      if (!open) exitCode = 1;
      opened.add(app);
    }
    if (opened.length == 2) {
      // Each switch has to take the front from the other. The PC itself reports whether it did.
      for (final app in [opened[0], opened[1], opened[0]]) {
        await Future<void>.delayed(const Duration(seconds: 1));
        final result = await client.start(app.id);
        stdout.writeln('SWITCH  to ${app.name}: $result');
        if (result != 'focused') exitCode = 1;
      }
    }
    for (final app in opened) {
      final closed = await client.closeApp(app.id, force: false);
      final after = (await find(app.name))!.running;
      stdout.writeln('CLOSE   ${app.name}: $closed, still open: $after');
      if (closed != 'closed' || after) exitCode = 1;
    }
    // A group, written the way the manager writes it. The phone has to notice it by the revision alone.
    if (opened.length == 2) {
      final (_, before) = await client.running();
      File('${Platform.environment['QUICKSTARTS_DATA_DIR']}/groups.json').writeAsStringSync(jsonEncode([
        {
          'id': 'ge2e',
          'name': 'E2E Group',
          'items': [
            {'appId': opened[0].id, 'delaySeconds': 0},
            {'appId': opened[1].id, 'delaySeconds': 2},
          ],
        }
      ]));
      final (_, after) = await client.running();
      final groups = await client.groups();
      stdout.writeln('GROUP   listed: ${groups.length == 1 && groups.first.appIds.length == 2}, revision changed: ${before != after}');
      if (groups.length != 1 || before == after) exitCode = 1;
      clock.reset();
      final started = await client.runGroup('ge2e', close: false);
      stdout.writeln('GROUP   start: ${started.map((r) => r.result).join(', ')} in ${clock.elapsedMilliseconds} ms');
      if (started.any((r) => r.result != 'started')) exitCode = 1;
      await Future<void>.delayed(const Duration(seconds: 3));
      final closed = await client.runGroup('ge2e', close: true);
      stdout.writeln('GROUP   close: ${closed.map((r) => r.result).join(', ')}');
      if (closed.any((r) => r.result != 'closed')) exitCode = 1;
    }

    // A custom app and a hidden one, written the way the manager writes them.
    final calculator = await find('Calculator');
    if (calculator != null && !(await find('Character Map'))!.running) {
      File('${Platform.environment['QUICKSTARTS_DATA_DIR']}/custom.json').writeAsStringSync(jsonEncode({
        'hidden': [calculator.id],
        'custom': [
          {'id': 'ce2e', 'name': 'E2E Custom', 'path': r'C:\Windows\System32\charmap.exe', 'arguments': '', 'workingDirectory': ''}
        ],
        'processNames': <String, String>{},
      }));
      await Future<void>.delayed(const Duration(seconds: 3));
      final custom = await find('E2E Custom');
      stdout.writeln('CUSTOM  listed: ${custom != null}, has icon: ${custom?.iconHash.isNotEmpty}, hidden app listed: ${await find('Calculator') != null}');
      if (custom == null || await find('Calculator') != null) exitCode = 1;
      try {
        await client.start(calculator.id);
        stdout.writeln('HIDDEN  start: NOT REFUSED');
        exitCode = 1;
      } on PcError catch (e) {
        stdout.writeln('HIDDEN  start refused: ${e.status}');
      }
      if (custom != null) {
        final started = await client.start(custom.id);
        var open = false;
        for (var i = 0; i < 20 && !open; i++) {
          await Future<void>.delayed(const Duration(milliseconds: 250));
          open = (await find('E2E Custom'))!.running;
        }
        final closed = await client.closeApp(custom.id, force: false);
        stdout.writeln('CUSTOM  $started, seen open: $open, close: $closed');
        if (!open || closed != 'closed') exitCode = 1;
      }
    }
    final first = (await client.apps()).first;
    await client.setPinned(first.id, true);
    stdout.writeln('PIN     kept: ${(await client.apps()).firstWhere((a) => a.id == first.id).pinned}');
  }
  client.close();

  Future<void> refused(String what, PinnedClient c) async {
    try {
      await c.apps();
      stdout.writeln('REFUSE  $what: NOT REFUSED');
      exitCode = 1;
    } on PcError catch (e) {
      stdout.writeln('REFUSE  $what: ${e.status}');
    } on HandshakeException {
      stdout.writeln('REFUSE  $what: handshake rejected');
    } finally {
      c.close();
    }
  }

  await refused('wrong token', PinnedClient(host: pc.hosts.first, port: pc.port, pin: pc.pin, token: 'nope'));
  await refused('wrong certificate pin', PinnedClient(host: pc.hosts.first, port: pc.port, pin: '00', token: pc.token));
  try {
    await PinnedClient.pair(code, 'second use');
    stdout.writeln('REFUSE  reused code: NOT REFUSED');
    exitCode = 1;
  } on PcError catch (e) {
    stdout.writeln('REFUSE  reused code: ${e.status}');
  }
}
