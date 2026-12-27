import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../floating/floating.dart';
import '../pc/client.dart';
import '../state.dart';
import 'app_actions.dart';
import 'common.dart';
import 'filters.dart';
import 'groups.dart';
import 'options.dart';
import 'running_page.dart';

const _tileColours = [
  Color(0xFF2563EB), Color(0xFFB45309), Color(0xFFBE185D), Color(0xFF0F766E),
  Color(0xFF7C3AED), Color(0xFFB91C1C), Color(0xFF047857), Color(0xFF4338CA),
];

bool _isCategory(String id) => id != 'all' && id != 'open' && id != 'pinned';

/// The app drawer, and the states that replace it when the PC cannot be used.
class AppsPage extends StatefulWidget {
  const AppsPage(this.state, {super.key, required this.onWake, required this.options, required this.searching, required this.onCloseSearch});
  final AppState state;
  final VoidCallback onWake;
  final PcOptions options;

  /// The search field shows above the filters while this is true.
  final bool searching;
  final VoidCallback onCloseSearch;

  @override
  State<AppsPage> createState() => _AppsPageState();
}

class _AppsPageState extends State<AppsPage> {
  String _filter = 'all';
  final _query = TextEditingController();
  final _focus = FocusNode();

  AppState get state => widget.state;

  @override
  void initState() {
    super.initState();
    _query.addListener(() => setState(() {}));
  }

  @override
  void didUpdateWidget(AppsPage old) {
    super.didUpdateWidget(old);
    if (widget.searching && !old.searching) _focus.requestFocus();
    if (!widget.searching && old.searching) _query.clear();
  }

  @override
  void dispose() {
    _query.dispose();
    _focus.dispose();
    super.dispose();
  }

  String get _text => widget.searching ? _query.text : '';

  void _clear() {
    _query.clear();
    setState(() => _filter = 'all');
    state.setView(sort: AppSort.az, type: 'any');
  }

  Future<void> _openView(BuildContext screen) => showFloatingSheet<void>(
        screen,
        builder: (sheet) => ListenableBuilder(
          listenable: state,
          builder: (context, _) {
            Widget row(String label, bool selected, VoidCallback pick) => ListTile(
                  minTileHeight: 52,
                  title: Text(label),
                  trailing: selected ? const Icon(Icons.check_rounded) : null,
                  selected: selected,
                  onTap: pick,
                );
            Widget heading(String text) => Padding(
                  padding: const EdgeInsets.fromLTRB(24, 8, 24, 0),
                  child: Semantics(header: true, child: Text(text, style: Theme.of(context).textTheme.labelLarge)),
                );
            return Column(mainAxisSize: MainAxisSize.min, children: [
              heading('Sort by'),
              row('A to Z', state.sort == AppSort.az, () => state.setView(sort: AppSort.az)),
              row('Recently used', state.sort == AppSort.recent, () => state.setView(sort: AppSort.recent)),
              row('Recently added', state.sort == AppSort.added, () => state.setView(sort: AppSort.added)),
              const Divider(height: 16, indent: 24, endIndent: 24),
              heading('Show'),
              for (final e in appTypes.entries) row(e.value, state.typeFilter == e.key, () => state.setView(type: e.key)),
              const Divider(height: 16, indent: 24, endIndent: 24),
              ListTile(
                minTileHeight: 52,
                title: Text('Reset', style: TextStyle(color: Theme.of(context).colorScheme.primary)),
                onTap: () {
                  state.setView(sort: AppSort.az, type: 'any');
                  Navigator.pop(sheet);
                },
              ),
            ]);
          },
        ),
      );

  @override
  Widget build(BuildContext context) {
    final message = linkMessage(state, widget.onWake);
    final ready = message == null && state.apps.isNotEmpty;
    final chips = chipsFor(state.apps, state.typeFilter);
    final filter = chips.any((c) => c.id == _filter) ? _filter : 'all';
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      PcHeader(state),
      if (ready && widget.searching) _searchField(context),
      if (ready) _filters(context, chips, filter),
      Expanded(
        child: message ??
            (state.apps.isEmpty
                ? Message(icon: Icons.apps_rounded, title: 'No apps found', text: 'The PC has not reported any apps yet.', primary: ('Try again', state.refresh))
                : RefreshIndicator(onRefresh: state.refresh, child: _content(context, filter))),
      ),
    ]);
  }

  Widget _searchField(BuildContext context) => Padding(
        padding: const EdgeInsets.fromLTRB(16, 0, 16, 8),
        child: TextField(
          controller: _query,
          focusNode: _focus,
          textInputAction: TextInputAction.search,
          decoration: InputDecoration(
            hintText: 'Search apps and options',
            prefixIcon: const Icon(Icons.search_rounded),
            suffixIcon: IconButton(tooltip: 'Close search', icon: const Icon(Icons.close_rounded), onPressed: widget.onCloseSearch),
            filled: true,
            fillColor: Theme.of(context).colorScheme.surfaceContainer,
            border: OutlineInputBorder(borderRadius: BorderRadius.circular(28), borderSide: BorderSide.none),
          ),
        ),
      );

  Widget _filters(BuildContext screen, List<FilterChipInfo> chips, String filter) {
    final active = state.sort != AppSort.az || state.typeFilter != 'any';
    return Row(children: [
      Expanded(
        child: SingleChildScrollView(
          scrollDirection: Axis.horizontal,
          padding: const EdgeInsets.fromLTRB(16, 0, 4, 4),
          child: Row(children: [
            for (var i = 0; i < chips.length; i++) ...[
              // A thin line between the status chips and the categories.
              if (_isCategory(chips[i].id) && !_isCategory(chips[i - 1].id)) const SizedBox(height: 24, child: VerticalDivider(width: 17)),
              Padding(
                padding: const EdgeInsets.only(right: 8),
                child: ChoiceChip(
                  label: Text('${chips[i].label} · ${chips[i].count}'),
                  selected: chips[i].id == filter,
                  onSelected: (_) => setState(() => _filter = chips[i].id),
                ),
              ),
            ],
          ]),
        ),
      ),
      Padding(
        padding: const EdgeInsets.only(right: 12, bottom: 4),
        child: Semantics(
          label: 'Sort and filter. Now: ${viewLabel(state.sort, state.typeFilter)}',
          button: true,
          excludeSemantics: true,
          // Just the icon while nothing is changed, so the chips keep the room; the choice in force is spelled out.
          // Never wider than half the screen, so large text cannot push it off.
          child: active
              ? ConstrainedBox(
                  constraints: BoxConstraints(maxWidth: MediaQuery.sizeOf(screen).width * 0.5),
                  child: ActionChip(
                    avatar: const Icon(Icons.tune_rounded, size: 20),
                    label: Text(viewLabel(state.sort, state.typeFilter), maxLines: 1, overflow: TextOverflow.ellipsis),
                    backgroundColor: Theme.of(screen).colorScheme.secondaryContainer,
                    onPressed: () => _openView(screen),
                  ),
                )
              : IconButton.outlined(
                  tooltip: 'Sort and filter',
                  icon: const Icon(Icons.tune_rounded),
                  onPressed: () => _openView(screen),
                ),
        ),
      ),
    ]);
  }

  Widget _content(BuildContext screen, String filter) {
    final query = _text.trim();
    List<PcApp> list(String f) =>
        viewOf(state.apps, filter: f, type: state.typeFilter, query: query, sort: state.sort, recent: state.recent);
    final options = findOptions([...widget.options.all, ...viewOptions(widget.options.screen, state)], query);
    final shown = list(filter);

    if (filter == 'open' && query.isEmpty) {
      return shown.isEmpty
          ? ListView(physics: const AlwaysScrollableScrollPhysics(), children: [
              SizedBox(height: 320, child: Message(icon: Icons.web_asset_off_rounded, title: 'Nothing is open', text: 'Apps you open on ${state.pc!.name} appear here.')),
            ])
          : OpenList(state, shown);
    }
    if (shown.isEmpty && options.isEmpty) {
      return ListView(physics: const AlwaysScrollableScrollPhysics(), children: [
        SizedBox(
          height: 360,
          child: Message(
            icon: Icons.search_off_rounded,
            title: query.isEmpty ? 'No apps match' : 'No apps or options match',
            text: query.isEmpty ? 'Nothing on this PC fits this filter.' : 'Try another word, such as an app name, lock or sort.',
            primary: ('Clear filter', _clear),
          ),
        ),
      ]);
    }
    // The Pinned and Open rows above the list follow only A to Z; with any other order the list itself is the order, so an app
    // that was never used cannot sit at the top just because it is pinned or open.
    final sectioned = filter == 'all' && query.isEmpty && state.sort == AppSort.az;
    return _Grid(state, shown: shown, plain: !sectioned, groupsRow: filter == 'all' && query.isEmpty, query: query, options: options, pinned: list('pinned'), open: list('open'));
  }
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

/// The menu button, the PC's name and how it is doing.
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
    // Held sideways the screen is short: the header gives back some of its height.
    final sideways = MediaQuery.orientationOf(context) == Orientation.landscape;
    return Padding(
      padding: sideways ? const EdgeInsets.fromLTRB(8, 2, 16, 0) : const EdgeInsets.fromLTRB(8, 12, 16, 4),
      child: Row(children: [
        IconButton(
          tooltip: 'PC options',
          iconSize: 26,
          constraints: BoxConstraints.tightFor(width: sideways ? 44 : 48, height: sideways ? 44 : 48),
          icon: const Icon(Icons.menu_rounded),
          onPressed: () => Scaffold.of(context).openDrawer(),
        ),
        const SizedBox(width: 4),
        // Wraps under the name when the text is large, so neither is squeezed.
        Expanded(
          child: Wrap(spacing: 12, runSpacing: 4, crossAxisAlignment: WrapCrossAlignment.center, children: [
            Semantics(header: true, child: Text(state.pc!.name, style: theme.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700))),
            // Icon and words, so the status does not depend on colour.
            Chip(avatar: Icon(icon, size: 16), label: Text(label)),
          ]),
        ),
      ]),
    );
  }
}

class _Grid extends StatelessWidget {
  const _Grid(this.state,
      {required this.shown, required this.plain, required this.groupsRow, required this.query, required this.options, required this.pinned, required this.open});
  final AppState state;
  final List<PcApp> shown, pinned, open;

  /// A filter or a search is on: one list instead of Pinned, Open and All apps.
  final bool plain;

  /// The row of groups sits above the apps in the unfiltered view, in whatever order they are sorted.
  final bool groupsRow;
  final String query;
  final List<PcOption> options;

  @override
  Widget build(BuildContext context) {
    final textScale = MediaQuery.textScalerOf(context).scale(12) / 12;
    final delegate = SliverGridDelegateWithMaxCrossAxisExtent(maxCrossAxisExtent: 100, mainAxisExtent: 92 + 20 * textScale);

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

    final noun = query.isEmpty ? (shown.length == 1 ? 'app' : 'apps') : (shown.length == 1 ? 'result' : 'results');
    // A pinned app stays where it was put even while open, so it is not listed twice up here.
    final openOnly = open.where((a) => !a.pinned).toList();

    return CustomScrollView(physics: const AlwaysScrollableScrollPhysics(), slivers: [
      if (groupsRow && state.groups.isNotEmpty) SliverToBoxAdapter(child: GroupRow(state, screen: context)),
      if (plain) ...[
        if (shown.isNotEmpty) ...[heading('${shown.length} $noun'), grid(shown)],
      ] else ...[
        if (pinned.isNotEmpty) ...[heading('Pinned'), grid(pinned)],
        if (openOnly.isNotEmpty) ...[heading('Open'), grid(openOnly)],
        // Every app keeps its place here, whatever is shown above.
        if (pinned.isNotEmpty || openOnly.isNotEmpty) heading('All apps'),
        grid(shown),
      ],
      if (options.isNotEmpty) ...[
        heading('Options · ${options.length}'),
        SliverPadding(
          padding: const EdgeInsets.symmetric(horizontal: 16),
          sliver: SliverList.builder(
            itemCount: options.length,
            itemBuilder: (context, i) => _OptionRow(options[i]),
          ),
        ),
      ],
      // The bar's height arrives as bottom padding, so the last row can scroll clear of it.
      SliverToBoxAdapter(child: SizedBox(height: MediaQuery.paddingOf(context).bottom + 8)),
    ]);
  }
}

class _OptionRow extends StatelessWidget {
  const _OptionRow(this.option);
  final PcOption option;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Padding(
      padding: const EdgeInsets.only(bottom: 6),
      child: Card(
        child: ListTile(
          minTileHeight: 56,
          leading: CircleAvatar(
            backgroundColor: scheme.surfaceContainerHighest,
            child: Icon(option.icon, color: option.danger ? scheme.error : scheme.onSurface),
          ),
          title: Text(option.label, style: option.danger ? TextStyle(color: scheme.error) : null),
          subtitle: Text(option.hint),
          onTap: option.run,
        ),
      ),
    );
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
