
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../pc/client.dart';
import '../state.dart';
import 'app_actions.dart';
import 'common.dart';
import 'groups.dart';

const _tileColours = [
  Color(0xFF2563EB), Color(0xFFB45309), Color(0xFFBE185D), Color(0xFF0F766E),
  Color(0xFF7C3AED), Color(0xFFB91C1C), Color(0xFF047857), Color(0xFF4338CA),
];

/// The app drawer, and the states that replace it when the PC cannot be used.
class AppsPage extends StatelessWidget {
  const AppsPage(this.state, {super.key, required this.onWake});
  final AppState state;
  final VoidCallback onWake;

  @override
  Widget build(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        PcHeader(state),
        Expanded(
          child: linkMessage(state, onWake) ??
              (state.apps.isEmpty
                  ? Message(icon: Icons.apps_rounded, title: 'No apps found', text: 'The PC has not reported any apps yet.', primary: ('Try again', state.refresh))
                  : RefreshIndicator(onRefresh: state.refresh, child: _Grid(state))),
        ),
      ]);
}

/// What to show instead of a list when the PC cannot be used; null while it is online.
Widget? linkMessage(AppState state, VoidCallback onWake) {
  final name = state.pc!.name;
  return switch (state.link) {
    PcLink.online => null,
    PcLink.signedOut =>
      Message(icon: Icons.lock_rounded, title: 'Nobody is signed in', text: 'Sign in on $name to see its apps.', primary: ('Try again', state.refresh)),
    PcLink.paused => Message(
        icon: Icons.pause_circle_rounded,
        title: 'Remote control is paused',
        text: 'Resume it from the Quick Starts tray icon on $name.',
        primary: ('Try again', state.refresh)),
    PcLink.offline => Message(
        icon: Icons.wifi_off_rounded,
        title: '$name is offline',
        text: 'It may be asleep, or this phone is on a different network.',
        primary: ('Wake PC', onWake),
        secondary: ('Try again', state.refresh)),
    _ => Message(icon: Icons.computer_rounded, title: 'Connecting', text: 'Looking for $name.', busy: true),
  };
}

class PcHeader extends StatelessWidget {
  const PcHeader(this.state, {super.key});
  final AppState state;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final (label, icon) = switch (state.link) {
      PcLink.online => ('Online', Icons.check_circle_rounded),
      PcLink.signedOut => ('Signed out', Icons.lock_rounded),
      PcLink.paused => ('Paused', Icons.pause_circle_rounded),
      PcLink.offline => ('Offline', Icons.cloud_off_rounded),
      _ => ('Connecting', Icons.sync_rounded),
    };
    return Padding(
      padding: const EdgeInsets.fromLTRB(20, 20, 20, 12),
      child: Wrap(spacing: 12, runSpacing: 8, alignment: WrapAlignment.spaceBetween, crossAxisAlignment: WrapCrossAlignment.center, children: [
        Semantics(header: true, child: Text(state.pc!.name, style: theme.textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w700))),
        // Icon and words, so the status does not depend on colour.
        Chip(avatar: Icon(icon, size: 16), label: Text(label)),
      ]),
    );
  }
}

class _Grid extends StatelessWidget {
  const _Grid(this.state);
  final AppState state;

  @override
  Widget build(BuildContext context) {
    final textScale = MediaQuery.textScalerOf(context).scale(12) / 12;
    final delegate = SliverGridDelegateWithMaxCrossAxisExtent(maxCrossAxisExtent: 100, mainAxisExtent: 92 + 20 * textScale);
    // A pinned app stays where it was put even while open, so it is not listed twice up here.
    final pinned = state.apps.where((a) => a.pinned).toList();
    final open = state.apps.where((a) => a.running && !a.pinned).toList();

    // The screen's context, not the tile's: a tile can be gone by the time the PC answers.
    Widget grid(List<PcApp> apps) => SliverPadding(
          padding: const EdgeInsets.symmetric(horizontal: 12),
          sliver: SliverGrid.builder(
              gridDelegate: delegate, itemCount: apps.length, itemBuilder: (_, i) => _Tile(state, apps[i], screen: context)),
        );
    Widget heading(String text) => SliverToBoxAdapter(
          child: Padding(
            padding: const EdgeInsets.fromLTRB(20, 4, 20, 4),
            child: Semantics(
                header: true,
                child: Text(text, style: Theme.of(context).textTheme.labelLarge?.copyWith(color: Theme.of(context).colorScheme.onSurfaceVariant))),
          ),
        );

    return CustomScrollView(physics: const AlwaysScrollableScrollPhysics(), slivers: [
      if (state.groups.isNotEmpty) SliverToBoxAdapter(child: GroupRow(state, screen: context)),
      if (pinned.isNotEmpty) ...[heading('Pinned'), grid(pinned)],
      if (open.isNotEmpty) ...[heading('Open'), grid(open)],
      // Every app keeps its place here, whatever is shown above.
      if (pinned.isNotEmpty || open.isNotEmpty) heading('All apps'),
      grid(state.apps),
      // The bar's height arrives as bottom padding, so the last row can scroll clear of it.
      SliverToBoxAdapter(child: SizedBox(height: MediaQuery.paddingOf(context).bottom + 8)),
    ]);
  }
}

class _Tile extends StatelessWidget {
  const _Tile(this.state, this.app, {required this.screen});
  final AppState state;
  final PcApp app;
  final BuildContext screen;

  @override
  Widget build(BuildContext context) => Semantics(
        hint: app.running ? 'Open. Tap to switch to it, hold for more.' : 'Tap to start, hold for more.',
        child: InkWell(
          borderRadius: BorderRadius.circular(16),
          onTap: () => startApp(screen, state, app),
          onLongPress: () {
            HapticFeedback.mediumImpact();
            showAppSheet(screen, state, app);
          },
          child: Padding(
            padding: const EdgeInsets.symmetric(vertical: 8, horizontal: 4),
            child: Column(children: [
              AppIcon(state, app, size: 56),
              const SizedBox(height: 6),
              Text(app.name, maxLines: 1, overflow: TextOverflow.ellipsis, style: const TextStyle(fontSize: 12)),
              const SizedBox(height: 2),
              // Always present, so tiles do not move when an app opens.
              SizedBox(
                height: 6,
                child: app.running
                    ? Semantics(label: 'Open', child: Icon(Icons.circle, size: 6, color: Theme.of(context).colorScheme.primary))
                    : null,
              ),
            ]),
          ),
        ),
      );
}

/// The real Windows icon, or initials while it loads or if there is none.
class AppIcon extends StatelessWidget {
  const AppIcon(this.state, this.app, {super.key, required this.size});
  final AppState state;
  final PcApp app;
  final double size;

  @override
  Widget build(BuildContext context) {
    final initials = Container(
      width: size,
      height: size,
      alignment: Alignment.center,
      decoration: BoxDecoration(
          color: _tileColours[app.id.hashCode % _tileColours.length], borderRadius: BorderRadius.circular(size / 4)),
      child: Text(app.name.characters.take(2).toString(),
          textScaler: TextScaler.noScaling, style: TextStyle(color: Colors.white, fontWeight: FontWeight.w700, fontSize: size / 3)),
    );
    return ExcludeSemantics(
      child: FutureBuilder<Uint8List?>(
        future: state.icon(app),
        builder: (context, snapshot) => snapshot.data == null
            ? initials
            : Image.memory(snapshot.data!, width: size, height: size, gaplessPlayback: true, errorBuilder: (_, _, _) => initials),
      ),
    );
  }
}
