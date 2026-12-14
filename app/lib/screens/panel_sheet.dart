import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../floating/floating.dart';
import '../pc/client.dart';
import '../state.dart';
import 'common.dart';

/// Shows what a plugin offers for [app] and carries out the choice. The phone only draws; the PC decides.
Future<void> showPanel(BuildContext screen, AppState state, PcApp app) async {
  final Panel panel;
  try {
    panel = await state.panel(app);
  } on PcError catch (e) {
    if (screen.mounted) say(screen, e.message);
    return;
  }
  if (!screen.mounted) return;

  final chosen = await showFloatingSheet<PanelItem>(screen, builder: (sheet) {
    final theme = Theme.of(sheet);
    const known = {'choice', 'button', 'toggle', 'message'};
    return Column(mainAxisSize: MainAxisSize.min, children: [
      ListTile(title: Text(panel.title, style: theme.textTheme.titleLarge), subtitle: panel.text == null ? null : Text(panel.text!)),
      for (final item in panel.items)
        switch (item.type) {
          'choice' => ListTile(
              selected: item.current,
              leading: Icon(item.current ? Icons.radio_button_checked_rounded : Icons.radio_button_off_rounded),
              title: Text(item.label ?? ''),
              subtitle: item.detail == null ? null : Text(item.detail!),
              onTap: () => Navigator.pop(sheet, item)),
          'button' => Padding(
              padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 4),
              child: SizedBox(
                  width: double.infinity, child: FilledButton(onPressed: () => Navigator.pop(sheet, item), child: Text(item.label ?? ''))),
            ),
          'toggle' => SwitchListTile(value: item.current, title: Text(item.label ?? ''), onChanged: (_) => Navigator.pop(sheet, item)),
          'message' => ListTile(leading: const Icon(Icons.info_outline_rounded), title: Text(item.text ?? '')),
          _ => const SizedBox.shrink(),
        },
      // Something newer than this app: say so instead of silently leaving it out.
      if (panel.items.any((i) => !known.contains(i.type)))
        ListTile(leading: const Icon(Icons.system_update_rounded), title: Text(panel.fallback ?? 'Update the phone app to see everything here.')),
    ]);
  });
  if (chosen?.id == null || !screen.mounted) return;

  if (chosen!.confirm != null) {
    final sure = await showDialog<bool>(
      context: screen,
      builder: (context) => AlertDialog(
        title: Text(chosen.label ?? panel.title),
        content: Text(chosen.confirm!),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Cancel')),
          FilledButton(onPressed: () => Navigator.pop(context, true), child: const Text('Continue')),
        ],
      ),
    );
    if (sure != true || !screen.mounted) return;
  }

  HapticFeedback.lightImpact();
  say(screen, 'Starting ${app.name}');
  try {
    final (result, message) = await state.act(app, chosen.id!);
    if (!screen.mounted) return;
    if (message != null) {
      say(screen, message);
    } else if (result == 'notFocused') {
      say(screen, '${app.name} is open, but Windows kept it in the background.');
    }
  } on PcError catch (e) {
    if (screen.mounted) say(screen, e.message);
  }
}
