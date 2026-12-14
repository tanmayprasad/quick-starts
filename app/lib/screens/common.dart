import 'package:flutter/material.dart';

/// Full-screen message with up to two actions: pairing, offline, signed out, empty.
class Message extends StatelessWidget {
  const Message(
      {super.key, required this.icon, required this.title, required this.text, this.primary, this.secondary, this.footer = const [], this.busy = false});

  final IconData icon;
  final String title, text;
  final (String, VoidCallback)? primary, secondary;

  /// Extra content under the buttons.
  final List<Widget> footer;
  final bool busy;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Center(
      child: SingleChildScrollView(
        padding: EdgeInsets.fromLTRB(32, 32, 32, 32 + MediaQuery.paddingOf(context).bottom),
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          Container(
            width: 96,
            height: 96,
            decoration: BoxDecoration(color: theme.colorScheme.secondaryContainer, borderRadius: BorderRadius.circular(32)),
            child: busy ? const Center(child: CircularProgressIndicator()) : Icon(icon, size: 44, color: theme.colorScheme.primary),
          ),
          const SizedBox(height: 24),
          Semantics(header: true, child: Text(title, textAlign: TextAlign.center, style: theme.textTheme.headlineSmall)),
          const SizedBox(height: 12),
          Text(text, textAlign: TextAlign.center, style: theme.textTheme.bodyLarge?.copyWith(color: theme.colorScheme.onSurfaceVariant)),
          const SizedBox(height: 24),
          if (primary case (final label, final run))
            SizedBox(width: double.infinity, child: FilledButton(onPressed: busy ? null : run, child: Text(label))),
          if (secondary case (final label, final run))
            SizedBox(width: double.infinity, child: TextButton(onPressed: busy ? null : run, child: Text(label))),
          ...footer,
        ]),
      ),
    );
  }
}

void say(BuildContext context, String message) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(message)));
}
