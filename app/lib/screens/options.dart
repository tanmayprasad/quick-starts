/// The things the phone can do besides starting apps. The menu lists the PC ones; search finds all of them.
library;

import 'package:flutter/material.dart';

import '../pc/client.dart';
import '../state.dart';
import 'about_screen.dart';
import 'settings_screen.dart';
import 'common.dart';
import 'filters.dart';

class PcOption {
  const PcOption({required this.label, required this.icon, required this.keywords, required this.run, this.danger = false, this.hint = 'PC option'});

  final String label, keywords, hint;
  final IconData icon;

  /// Shown in the error colour: it ends something or cannot be undone from the phone.
  final bool danger;
  final Future<void> Function() run;
}

/// The PC options, built for one screen. [screen] is the context that stays alive after the menu has closed,
/// so confirmation dialogs and messages still appear.
class PcOptions {
  PcOptions(this.screen, this.state, {required this.onWake});

  final BuildContext screen;
  final AppState state;
  final Future<void> Function() onWake;

  String get _name => state.pc!.name;
  bool get _online => state.link == PcLink.online;

  PcOption get wake => PcOption(
      label: 'Wake PC', icon: Icons.wb_sunny_rounded, keywords: 'wake turn on start power', run: onWake);

  PcOption get reconnect => PcOption(
      label: 'Reconnect',
      icon: Icons.refresh_rounded,
      keywords: 'reconnect refresh connection find',
      run: () async {
        say(screen, 'Looking for $_name…');
        await state.refresh();
      });

  PcOption get lock => _power('lock', 'Lock', Icons.lock_rounded, 'lock screen secure', 'Apps keep running. Sign in on the PC to use it again.');
  PcOption get restart => _power('restart', 'Restart', Icons.restart_alt_rounded, 'restart reboot',
      'The phone can reach it again only after you sign in on the PC.',
      danger: true);
  PcOption get shutDown => _power('shutdown', 'Shut down', Icons.power_settings_new_rounded, 'shut down shutdown power off turn off',
      'You cannot turn it on again from the phone.',
      danger: true);

  /// The app's own settings, not the PC's: the touchpad, haptics and shortcuts.
  PcOption get settings => PcOption(
      label: 'Settings',
      icon: Icons.settings_rounded,
      hint: 'App option',
      keywords: 'settings preferences touchpad pointer speed haptic vibration vibrate palm edge shortcuts scrolling tap',
      run: () async {
        await Navigator.of(screen).push(MaterialPageRoute<void>(builder: (_) => SettingsScreen(state)));
      });

  PcOption get about => PcOption(
      label: 'About and help',
      icon: Icons.help_outline_rounded,
      keywords: 'about help version instructions guide support licence privacy',
      run: () async {
        await Navigator.of(screen).push(MaterialPageRoute<void>(builder: (_) => const AboutScreen()));
      });

  PcOption get forget => PcOption(
      label: 'Forget this PC',
      icon: Icons.link_off_rounded,
      keywords: 'forget unpair remove disconnect',
      danger: true,
      run: () async {
        final sure = await _confirm('Forget this PC?', 'You will need to scan a new code to use it again. Also remove this phone on the PC.', 'Forget');
        if (sure) await state.forget();
      });

  /// Power actions only make sense while the PC answers.
  List<PcOption> get power => _online ? [lock, restart, shutDown] : const [];

  /// Everything search can find, in the order the menu shows it.
  List<PcOption> get all => [wake, reconnect, ...power, settings, about, forget];

  PcOption _power(String action, String label, IconData icon, String keywords, String consequence, {bool danger = false}) => PcOption(
        label: label,
        icon: icon,
        keywords: keywords,
        danger: danger,
        run: () async {
          if (!await _confirm('$label $_name?', consequence, label)) return;
          try {
            await state.power(action);
            if (screen.mounted) say(screen, action == 'lock' ? '$_name is locked.' : 'Sent. If something is unsaved, $_name waits for you there.');
          } on PcError catch (e) {
            if (screen.mounted) say(screen, e.message);
          }
        },
      );

  Future<bool> _confirm(String title, String text, String action) async {
    final sure = await showDialog<bool>(
      context: screen,
      builder: (context) => AlertDialog(
        title: Text(title),
        content: Text(text),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Cancel')),
          FilledButton(onPressed: () => Navigator.pop(context, true), child: Text(action)),
        ],
      ),
    );
    return sure == true;
  }
}

/// Sorting and type choices, so search can offer them too.
List<PcOption> viewOptions(BuildContext screen, AppState state) {
  PcOption o(String label, String keywords, Future<void> Function() change, String message) => PcOption(
      label: label,
      icon: Icons.tune_rounded,
      keywords: keywords,
      hint: 'View option',
      run: () async {
        await change();
        if (screen.mounted) say(screen, message);
      });
  return [
    o('Sort A to Z', 'sort order alphabetical name', () => state.setView(sort: AppSort.az), 'Sorted A to Z'),
    o('Sort by recently used', 'sort order recent latest used', () => state.setView(sort: AppSort.recent), 'Sorted by recently used'),
    o('Sort by recently added', 'sort order new newest added installed', () => state.setView(sort: AppSort.added), 'Sorted by recently added'),
    o('Show desktop apps only', 'filter type desktop programs', () => state.setView(type: 'desktop'), 'Showing desktop apps'),
    o('Show Store apps only', 'filter type store microsoft', () => state.setView(type: 'store'), 'Showing Store apps'),
  ];
}

/// The options whose name or keywords contain [query].
List<PcOption> findOptions(List<PcOption> options, String query) {
  final q = query.trim().toLowerCase();
  if (q.isEmpty) return const [];
  return options.where((o) => '${o.label} ${o.keywords}'.toLowerCase().contains(q)).toList();
}
