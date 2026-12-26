import 'package:flutter/material.dart';

import '../floating/floating.dart';
import '../state.dart';
import 'apps_page.dart';
import 'common.dart';
import 'options.dart';
import 'pc_drawer.dart';

class HomeShell extends StatefulWidget {
  const HomeShell(this.state, {super.key});
  final AppState state;

  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  int _tab = 0;
  bool _searching = false;

  AppState get state => widget.state;

  // Control and Dock are planned (docs/backlog.md, Sprints 10 and 11): shown dimmed, with a card saying so.
  static const _destinations = [
    FloatingDestination(icon: Icons.grid_view_rounded, label: 'Apps'),
    FloatingDestination(icon: Icons.mouse_rounded, label: 'Control', enabled: false),
    FloatingDestination(icon: Icons.desktop_windows_rounded, label: 'Dock', enabled: false),
  ];

  static const _soon = {
    1: ('Control', 'Use the phone as a touchpad and keyboard for this PC. Planned for a later update. Everything else works as it does now.'),
    2: ('Dock', 'Turn the phone into a dock with several screens: clock, media, volume, PC stats and your apps. Planned for a later update.'),
  };

  Future<void> _wake() async {
    try {
      await state.wake();
    } on Object {
      if (mounted) say(context, 'Could not send the wake signal. Check that Wi-Fi is on.');
      return;
    }
    if (!mounted) return;
    say(context, 'Wake signal sent. A PC in sleep may not respond to it.');
    // There is no reply to a wake signal, so look for the PC for a while.
    for (var i = 0; i < 6 && mounted && state.link != PcLink.online; i++) {
      await Future<void>.delayed(const Duration(seconds: 5));
      await state.refresh();
    }
  }

  void _comingSoon(int index) {
    final (title, text) = _soon[index]!;
    showFloatingSheet<void>(
      context,
      builder: (sheet) => Padding(
        padding: const EdgeInsets.symmetric(horizontal: 24, vertical: 8),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisSize: MainAxisSize.min, children: [
          Wrap(spacing: 8, crossAxisAlignment: WrapCrossAlignment.center, children: [
            Chip(label: const Text('Soon'), backgroundColor: Theme.of(sheet).colorScheme.primary, labelStyle: TextStyle(color: Theme.of(sheet).colorScheme.onPrimary)),
            Semantics(header: true, child: Text(title, style: Theme.of(sheet).textTheme.titleLarge)),
          ]),
          const SizedBox(height: 8),
          Text(text, style: Theme.of(sheet).textTheme.bodyLarge?.copyWith(color: Theme.of(sheet).colorScheme.onSurfaceVariant)),
          const SizedBox(height: 16),
          FilledButton(onPressed: () => Navigator.pop(sheet), child: const Text('Got it')),
        ]),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final options = PcOptions(context, state, onWake: _wake);
    return FloatingScaffold(
      destinations: _destinations,
      selectedIndex: _tab,
      onSelected: (i) => setState(() => _tab = i),
      onDisabled: _comingSoon,
      drawer: PcDrawer(state, options),
      companion: FloatingCompanion(
        icon: Icons.search_rounded,
        label: 'Search apps and options',
        selected: _searching,
        onPressed: () => setState(() => _searching = !_searching),
      ),
      body: SafeArea(
        bottom: false,
        child: AppsPage(
          state,
          onWake: _wake,
          options: options,
          searching: _searching,
          onCloseSearch: () => setState(() => _searching = false),
        ),
      ),
    );
  }
}
