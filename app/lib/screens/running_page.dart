import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../pc/client.dart';
import '../state.dart';
import 'app_actions.dart';
import 'apps_page.dart';
import 'common.dart';

/// What is open on the PC: tap to switch to it, close it with the button or a swipe.
class RunningPage extends StatelessWidget {
  const RunningPage(this.state, {super.key, required this.onWake});
  final AppState state;
  final VoidCallback onWake;

  @override
  Widget build(BuildContext context) => Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        PcHeader(state),
        Expanded(child: linkMessage(state, onWake) ?? _list(context)),
      ]);

  Widget _list(BuildContext screen) {
    final open = state.apps.where((a) => a.running).toList();
    if (open.isEmpty) {
      return Message(icon: Icons.web_asset_off_rounded, title: 'Nothing is open', text: 'Apps you open on ${state.pc!.name} appear here.');
    }
    final colours = Theme.of(screen).colorScheme;
    return RefreshIndicator(
      onRefresh: state.refresh,
      child: ListView.builder(
        physics: const AlwaysScrollableScrollPhysics(),
        padding: EdgeInsets.fromLTRB(16, 0, 16, MediaQuery.paddingOf(screen).bottom + 8),
        itemCount: open.length,
        itemBuilder: (_, i) {
          final app = open[i];
          return Padding(
            key: ValueKey(app.id),
            padding: const EdgeInsets.only(bottom: 8),
            child: Dismissible(
              key: ValueKey('swipe ${app.id}'),
              direction: DismissDirection.endToStart,
              background: Container(
                alignment: Alignment.centerRight,
                padding: const EdgeInsets.symmetric(horizontal: 20),
                decoration: BoxDecoration(color: colours.errorContainer, borderRadius: BorderRadius.circular(12)),
                child: Row(mainAxisSize: MainAxisSize.min, children: [
                  Icon(Icons.close_rounded, color: colours.onErrorContainer),
                  const SizedBox(width: 8),
                  Text('Close', style: TextStyle(color: colours.onErrorContainer)),
                ]),
              ),
              // The row stays until the PC says the app has closed; it may ask about unsaved work.
              confirmDismiss: (_) async {
                closeApp(screen, state, app);
                return false;
              },
              child: Card(
                margin: EdgeInsets.zero,
                child: ListTile(
                  leading: AppIcon(state, app, size: 40),
                  title: Text(app.name, maxLines: 1, overflow: TextOverflow.ellipsis),
                  subtitle: const Text('Tap to switch to it'),
                  onTap: () => _switchTo(screen, app),
                  onLongPress: () {
                    HapticFeedback.mediumImpact();
                    showAppSheet(screen, state, app);
                  },
                  trailing: IconButton(
                      tooltip: 'Close ${app.name}', icon: const Icon(Icons.close_rounded), onPressed: () => closeApp(screen, state, app)),
                ),
              ),
            ),
          );
        },
      ),
    );
  }

  // Straight to its window, even for an app with a plugin: it is already running.
  Future<void> _switchTo(BuildContext screen, PcApp app) => startApp(screen, state, app, askPlugin: false);
}
