import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../floating/floating.dart';
import '../pc/client.dart';
import '../state.dart';
import 'apps_page.dart';
import 'common.dart';
import 'panel_sheet.dart';

/// Each takes the screen's context, so messages still show after a sheet that asked for the action has closed.
Future<void> startApp(BuildContext context, AppState state, PcApp app, {bool askPlugin = true}) async {
  HapticFeedback.lightImpact();
  // A plugin has something to ask first.
  if (app.hasPanel && askPlugin) return showPanel(context, state, app);
  say(context, app.running ? 'Switching to ${app.name}' : 'Starting ${app.name}');
  try {
    final result = await state.start(app);
    if (result == 'notFocused' && context.mounted) {
      say(context, '${app.name} is open, but Windows kept it in the background.');
    }
  } on PcError catch (e) {
    if (context.mounted) say(context, e.message);
  }
}

Future<void> closeApp(BuildContext context, AppState state, PcApp app, {bool force = false}) async {
  say(context, 'Closing ${app.name}');
  final String result;
  try {
    result = await state.closeApp(app, force: force);
  } on PcError catch (e) {
    if (context.mounted) say(context, e.message);
    return;
  }
  if (!context.mounted) return;
  switch (result) {
    case 'closed':
      say(context, '${app.name} closed.');
    case 'notRunning':
      say(context, '${app.name} is not open.');
    case 'gameRunning':
      say(context, 'A game is running, so ${app.name} was left open.');
    case 'elevated':
      say(context, '${app.name} runs as administrator. Close it on the PC.');
    default:
      final messenger = ScaffoldMessenger.of(context)..hideCurrentSnackBar();
      messenger.showSnackBar(SnackBar(
        content: Text('${app.name} is still open. It may have unsaved work.'),
        duration: const Duration(seconds: 8),
        persist: false,
        action: SnackBarAction(label: 'Force close', onPressed: () => _confirmForce(context, state, app)),
      ));
  }
}

Future<void> _confirmForce(BuildContext context, AppState state, PcApp app) async {
  if (!context.mounted) return;
  final sure = await showDialog<bool>(
    context: context,
    builder: (context) => AlertDialog(
      title: Text('Force close ${app.name}?'),
      content: const Text('Anything you have not saved in it will be lost.'),
      actions: [
        TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Cancel')),
        FilledButton(onPressed: () => Navigator.pop(context, true), child: const Text('Force close')),
      ],
    ),
  );
  if (sure == true && context.mounted) await closeApp(context, state, app, force: true);
}

Future<void> _pin(BuildContext context, AppState state, PcApp app) async {
  try {
    await state.setPinned(app, !app.pinned);
  } on PcError catch (e) {
    if (context.mounted) say(context, e.message);
  }
}

void showAppSheet(BuildContext screen, AppState state, PcApp app) => showFloatingSheet<void>(
      screen,
      builder: (sheet) {
        Widget action(IconData icon, String label, VoidCallback run) => ListTile(
            leading: Icon(icon),
            title: Text(label),
            onTap: () {
              Navigator.pop(sheet);
              run();
            });
        return Column(mainAxisSize: MainAxisSize.min, children: [
          ListTile(
            leading: AppIcon(state, app, size: 40),
            title: Text(app.name, style: Theme.of(sheet).textTheme.titleLarge),
            subtitle: Text(
                '${switch (app.kind) { 'store' => 'Store app', 'custom' => 'Added on the PC', _ => 'Desktop app' }}${app.running ? ', open' : ''}'),
          ),
          action(app.running ? Icons.open_in_new_rounded : Icons.play_arrow_rounded, app.running ? 'Switch to' : 'Start',
              () => startApp(screen, state, app)),
          if (app.running) action(Icons.close_rounded, 'Close', () => closeApp(screen, state, app)),
          action(app.pinned ? Icons.push_pin_rounded : Icons.push_pin_outlined, app.pinned ? 'Unpin from top' : 'Pin to top',
              () => _pin(screen, state, app)),
        ]);
      },
    );
