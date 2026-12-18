import 'package:flutter/material.dart';

import '../floating/floating.dart';
import '../pc/client.dart';
import '../state.dart';
import 'about_screen.dart';
import 'app_actions.dart';
import 'apps_page.dart';
import 'common.dart';
import 'running_page.dart';

class HomeShell extends StatefulWidget {
  const HomeShell(this.state, {super.key});
  final AppState state;

  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  int _tab = 0;

  AppState get state => widget.state;

  static const _destinations = [
    FloatingDestination(icon: Icons.grid_view_rounded, label: 'Apps'),
    FloatingDestination(icon: Icons.web_asset_rounded, label: 'Running'),
    FloatingDestination(icon: Icons.computer_rounded, label: 'PC'),
  ];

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

  Future<void> _search() async {
    final chosen = await showSearch<PcApp?>(context: context, delegate: _AppSearch(state));
    // Started from this screen, so the message shows here after search has closed.
    if (chosen != null && mounted) await startApp(context, state, chosen);
  }

  @override
  Widget build(BuildContext context) => FloatingScaffold(
        destinations: _destinations,
        selectedIndex: _tab,
        onSelected: (i) => setState(() => _tab = i),
        companion: FloatingCompanion(
          icon: Icons.search_rounded,
          label: 'Search apps',
          onPressed: _search,
        ),
        body: SafeArea(
          bottom: false,
          child: switch (_tab) {
            0 => AppsPage(state, onWake: _wake),
            1 => RunningPage(state, onWake: _wake),
            _ => _PcPage(state, onWake: _wake),
          },
        ),
      );
}

class _PcPage extends StatelessWidget {
  const _PcPage(this.state, {required this.onWake});
  final AppState state;
  final VoidCallback onWake;

  Future<void> _forget(BuildContext context) async {
    final sure = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Forget this PC?'),
        content: const Text('You will need to scan a new code to use it again. Also remove this phone on the PC.'),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Cancel')),
          FilledButton(onPressed: () => Navigator.pop(context, true), child: const Text('Forget')),
        ],
      ),
    );
    if (sure == true) await state.forget();
  }

  /// Each is confirmed first, saying what it means for reaching the PC afterwards.
  Future<void> _power(BuildContext context, String action, String label, String consequence) async {
    final name = state.pc!.name;
    final sure = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text('$label $name?'),
        content: Text(consequence),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Cancel')),
          FilledButton(onPressed: () => Navigator.pop(context, true), child: Text(label)),
        ],
      ),
    );
    if (sure != true || !context.mounted) return;
    try {
      await state.power(action);
      if (context.mounted) say(context, action == 'lock' ? '$name is locked.' : 'Sent. If something is unsaved, $name waits for you there.');
    } on PcError catch (e) {
      if (context.mounted) say(context, e.message);
    }
  }

  @override
  Widget build(BuildContext context) => ListView(
        children: [
          PcHeader(state),
          for (final (icon, label, run) in [
            if (state.link == PcLink.online) ...[
              (Icons.lock_rounded, 'Lock', () => _power(context, 'lock', 'Lock', 'Apps keep running. Sign in on the PC to use it again.')),
              (
                Icons.restart_alt_rounded,
                'Restart',
                () => _power(context, 'restart', 'Restart', 'The phone can reach it again only after you sign in on the PC.')
              ),
              (
                Icons.power_settings_new_rounded,
                'Shut down',
                () => _power(context, 'shutdown', 'Shut down', 'You cannot turn it on again from the phone.')
              ),
            ],
            (Icons.wb_sunny_rounded, 'Wake PC', onWake),
            (Icons.refresh_rounded, 'Reconnect', state.refresh),
            (Icons.link_off_rounded, 'Forget this PC', () => _forget(context)),
            (Icons.help_outline_rounded, 'About & help', () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const AboutScreen()))),
          ])
            Padding(
              padding: const EdgeInsets.fromLTRB(16, 0, 16, 8),
              child: Card(child: ListTile(leading: Icon(icon), title: Text(label), onTap: run)),
            ),
          SizedBox(height: MediaQuery.paddingOf(context).bottom),
        ],
      );
}

class _AppSearch extends SearchDelegate<PcApp?> {
  _AppSearch(this.state);
  final AppState state;

  @override
  List<Widget> buildActions(BuildContext context) =>
      [IconButton(tooltip: 'Clear', icon: const Icon(Icons.clear_rounded), onPressed: () => query = '')];

  @override
  Widget buildLeading(BuildContext context) => BackButton(onPressed: () => close(context, null));

  @override
  Widget buildResults(BuildContext context) => _matches();

  @override
  Widget buildSuggestions(BuildContext context) => _matches();

  Widget _matches() {
    final found = state.apps.where((PcApp a) => a.name.toLowerCase().contains(query.trim().toLowerCase())).toList();
    if (found.isEmpty) return Center(child: Text(state.apps.isEmpty ? 'Connect to the PC to search its apps.' : 'No app by that name.'));
    return ListView.builder(
      itemCount: found.length,
      itemBuilder: (context, i) => ListTile(
        leading: AppIcon(state, found[i], size: 40),
        title: Text(found[i].name),
        onTap: () => close(context, found[i]),
        onLongPress: () => showAppSheet(context, state, found[i]),
      ),
    );
  }
}
