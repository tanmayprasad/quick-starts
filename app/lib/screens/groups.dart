import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../floating/floating.dart';
import '../pc/client.dart';
import '../state.dart';
import 'apps_page.dart';
import 'common.dart';

/// The groups made on the PC. Tap starts one; hold for closing it.
class GroupRow extends StatelessWidget {
  const GroupRow(this.state, {super.key, required this.screen});
  final AppState state;

  /// The screen's context, not the chip's: a chip can be gone by the time the PC answers.
  final BuildContext screen;

  @override
  Widget build(BuildContext context) => SingleChildScrollView(
        scrollDirection: Axis.horizontal,
        padding: const EdgeInsets.fromLTRB(16, 0, 16, 12),
        child: Row(children: [
          for (final group in state.groups)
            Padding(padding: const EdgeInsets.symmetric(horizontal: 4), child: _GroupChip(state, group, screen: screen)),
        ]),
      );
}

class _GroupChip extends StatelessWidget {
  const _GroupChip(this.state, this.group, {required this.screen});
  final AppState state;
  final PcGroup group;
  final BuildContext screen;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final busy = state.busyGroups.contains(group.id);
    final icons = state.appsOf(group).take(3).toList();
    return Semantics(
      button: true,
      hint: busy ? 'Working' : 'Tap to start all, hold for more.',
      child: Material(
        color: theme.colorScheme.secondaryContainer,
        borderRadius: BorderRadius.circular(24),
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: busy ? null : () => runGroup(screen, state, group),
          onLongPress: () {
            HapticFeedback.mediumImpact();
            showGroupSheet(screen, state, group);
          },
          child: ConstrainedBox(
            constraints: const BoxConstraints(minHeight: 48),
            child: Padding(
              padding: const EdgeInsets.fromLTRB(12, 8, 16, 8),
              child: Row(mainAxisSize: MainAxisSize.min, children: [
                if (busy)
                  const SizedBox.square(dimension: 24, child: CircularProgressIndicator(strokeWidth: 2.5))
                else
                  // Overlapped, so a long group stays short.
                  SizedBox(
                    width: 24.0 + 16 * (icons.isEmpty ? 0 : icons.length - 1),
                    height: 24,
                    child: Stack(children: [
                      for (var i = 0; i < icons.length; i++) Positioned(left: 16.0 * i, child: AppIcon(state, icons[i], size: 24)),
                    ]),
                  ),
                const SizedBox(width: 8),
                Text(group.name, style: theme.textTheme.labelLarge?.copyWith(color: theme.colorScheme.onSecondaryContainer)),
              ]),
            ),
          ),
        ),
      ),
    );
  }
}

/// Starts or closes a group, then says how it went; anything that did not work is listed.
Future<void> runGroup(BuildContext screen, AppState state, PcGroup group, {bool close = false}) async {
  HapticFeedback.lightImpact();
  say(screen, '${close ? 'Closing' : 'Starting'} ${group.name}');
  final List<GroupResult> results;
  try {
    results = await state.runGroup(group, close: close);
  } on PcError catch (e) {
    if (screen.mounted) say(screen, e.message);
    return;
  }
  if (!screen.mounted) return;

  const fine = {'started', 'alreadyOpen', 'closed', 'notRunning'};
  if (results.every((r) => fine.contains(r.result) && r.message == null)) {
    say(screen, '${group.name} ${close ? 'closed' : 'started'}.');
    return;
  }
  ScaffoldMessenger.of(screen).hideCurrentSnackBar();
  await showFloatingSheet<void>(screen, builder: (sheet) {
    final colours = Theme.of(sheet).colorScheme;
    return Column(mainAxisSize: MainAxisSize.min, children: [
      ListTile(title: Text(group.name, style: Theme.of(sheet).textTheme.titleLarge)),
      for (final r in results)
        ListTile(
          leading: fine.contains(r.result)
              ? Icon(Icons.check_circle_rounded, color: colours.primary)
              : Icon(Icons.error_rounded, color: colours.error),
          title: Text(r.name),
          subtitle: Text(r.message ?? describe(r.result)),
        ),
    ]);
  });
}

/// What a result of one app of a group means, in words.
String describe(String result) => switch (result) {
      'started' => 'Started',
      'alreadyOpen' => 'Already open',
      'done' => 'Not started',
      'closed' => 'Closed',
      'notRunning' => 'Was not open',
      'stillOpen' => 'Still open. It may have unsaved work.',
      'elevated' => 'Runs as administrator. Close it on the PC.',
      'gameRunning' => 'Left open: a game is running.',
      'missing' => 'Not on the phone\'s list any more',
      _ => 'Did not work',
    };

void showGroupSheet(BuildContext screen, AppState state, PcGroup group) => showFloatingSheet<void>(
      screen,
      builder: (sheet) {
        final apps = state.appsOf(group);
        Widget action(IconData icon, String label, {required bool close}) => ListTile(
            leading: Icon(icon),
            title: Text(label),
            enabled: !state.busyGroups.contains(group.id),
            onTap: () {
              Navigator.pop(sheet);
              runGroup(screen, state, group, close: close);
            });
        return Column(mainAxisSize: MainAxisSize.min, children: [
          ListTile(
            title: Text(group.name, style: Theme.of(sheet).textTheme.titleLarge),
            subtitle: Text(apps.map((a) => a.running ? '${a.name} (open)' : a.name).join(', ')),
          ),
          action(Icons.play_arrow_rounded, 'Start all', close: false),
          action(Icons.close_rounded, 'Close all', close: true),
        ]);
      },
    );
