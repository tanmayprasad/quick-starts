import 'package:flutter/material.dart';

import '../state.dart';
import 'options.dart';

/// The PC options: connection, power, About, and forgetting this PC last, on its own.
class PcDrawer extends StatelessWidget {
  const PcDrawer(this.state, this.options, {super.key});
  final AppState state;
  final PcOptions options;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    Widget item(PcOption o) => Padding(
          padding: const EdgeInsets.symmetric(horizontal: 8),
          child: ListTile(
            minTileHeight: 52,
            shape: const StadiumBorder(),
            leading: Icon(o.icon, color: o.danger ? theme.colorScheme.error : null),
            title: Text(o.label, style: o.danger ? TextStyle(color: theme.colorScheme.error) : null),
            onTap: () {
              // Close first, so a confirmation shows over the screen and not over a closing menu.
              Navigator.of(context).pop();
              o.run();
            },
          ),
        );
    const divider = Padding(padding: EdgeInsets.symmetric(vertical: 4, horizontal: 20), child: Divider(height: 1));

    return Drawer(
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.horizontal(right: Radius.circular(28))),
      child: SafeArea(
        child: ListView(children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(24, 24, 24, 12),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text('PC options', style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant)),
              Semantics(header: true, child: Text(state.pc!.name, style: theme.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700))),
              Text('Paired for home Wi-Fi only', style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant)),
            ]),
          ),
          item(options.wake),
          item(options.reconnect),
          if (options.power.isNotEmpty) ...[divider, for (final o in options.power) item(o)],
          divider,
          item(options.settings),
          item(options.about),
          divider,
          item(options.forget),
          Padding(
            padding: const EdgeInsets.fromLTRB(24, 16, 24, 16),
            child: Text('Quick Starts by tmesto', style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant)),
          ),
        ]),
      ),
    );
  }
}
