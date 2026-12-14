import 'package:flutter/material.dart';
import 'package:package_info_plus/package_info_plus.dart';
import 'package:url_launcher/url_launcher.dart';

import '../links.dart';
import 'common.dart';

/// Opens a web address in the browser, or says why it cannot.
Future<void> openLink(BuildContext context, String url) async {
  if (url.isEmpty) {
    say(context, 'The download page is not published yet.');
    return;
  }
  var opened = false;
  try {
    opened = await launchUrl(Uri.parse(url), mode: LaunchMode.externalApplication);
  } on Object {
    opened = false;
  }
  if (!opened && context.mounted) say(context, 'Could not open the browser. The address is $url');
}

const privacyText = '''
Quick Starts works only between your phone and your own PC, over your home network.

• No account, no server of ours, no advertising and no analytics. Nothing is sent to us.
• The phone stores the pairing with your PC, encrypted by Android. Forget this PC removes it.
• App names and icons are read from your PC and kept in memory only.
• The camera is used only to scan the pairing code. No pictures are taken or kept.
• Uninstalling the app removes everything it stored.''';

const _steps = [
  'Install and start Quick Starts for Windows on your PC.',
  'Connect the phone and the PC to the same network.',
  'In the PC window, open Phones and show the pairing code. Scan it with this app.',
];

const _uses = [
  'Tap an app to start it, or to bring it to the front if it is open.',
  'Hold an app to close it or pin it to the top.',
  'Use the search button to find an app by name.',
  'Add your own programs, folders and websites in the PC window.',
];

const _problems = [
  ('The phone cannot find the PC', 'Check both are on the same network (not a guest network) and that Quick Starts is in the PC\'s tray. When Windows Firewall asks, allow private networks.'),
  ('The PC shows as offline', 'A sleeping PC cannot be reached, and Modern Standby laptops cannot be woken from the phone.'),
  ('An app will not close', 'It may be asking to save work, or it runs as administrator. Close those on the PC.'),
  ('An app is missing', 'In the PC window, check it is switched on, or add it as a custom app.'),
];

class AboutScreen extends StatelessWidget {
  const AboutScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    Widget heading(String text) => Padding(
          padding: const EdgeInsets.fromLTRB(4, 20, 4, 8),
          child: Semantics(header: true, child: Text(text, style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700))),
        );
    Widget card(List<Widget> children) =>
        Card(child: Padding(padding: const EdgeInsets.symmetric(vertical: 8), child: Column(children: children)));

    return Scaffold(
      appBar: AppBar(title: const Text('About & help')),
      body: ListView(padding: EdgeInsets.fromLTRB(16, 8, 16, 24 + MediaQuery.paddingOf(context).bottom), children: [
        Column(children: [
          ExcludeSemantics(
            child: Image.asset('assets/logo.png',
                width: 88, height: 88, errorBuilder: (_, _, _) => Icon(Icons.grid_view_rounded, size: 72, color: theme.colorScheme.primary)),
          ),
          const SizedBox(height: 12),
          Text('Quick Starts', style: theme.textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w700)),
          FutureBuilder<PackageInfo>(
            future: PackageInfo.fromPlatform(),
            builder: (context, info) => Text(info.hasData ? 'Version ${info.data!.version} (${info.data!.buildNumber})' : 'Version',
                style: theme.textTheme.bodyMedium?.copyWith(color: theme.colorScheme.onSurfaceVariant)),
          ),
          Text('By $publisher', style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant)),
        ]),
        heading('Get started'),
        card([
          for (final (i, step) in _steps.indexed)
            ListTile(leading: CircleAvatar(radius: 14, child: Text('${i + 1}')), title: Text(step)),
          ListTile(
              leading: const Icon(Icons.download_rounded),
              title: const Text('Download the Windows app'),
              subtitle: const Text(windowsDownloadUrl == '' ? 'Not published yet' : windowsDownloadUrl),
              onTap: () => openLink(context, windowsDownloadUrl)),
        ]),
        heading('What you can do'),
        card([for (final use in _uses) ListTile(leading: const Icon(Icons.check_rounded), title: Text(use))]),
        heading('If something does not work'),
        card([
          for (final (question, answer) in _problems)
            ExpansionTile(
              shape: const Border(),
              title: Text(question),
              childrenPadding: const EdgeInsets.fromLTRB(16, 0, 16, 16),
              children: [Align(alignment: Alignment.centerLeft, child: Text(answer))],
            ),
        ]),
        heading('About'),
        card([
          ListTile(
            leading: const Icon(Icons.privacy_tip_outlined),
            title: const Text('Privacy'),
            onTap: () => showDialog<void>(
              context: context,
              builder: (context) => AlertDialog(
                title: const Text('Privacy'),
                content: const SingleChildScrollView(child: Text(privacyText)),
                actions: [TextButton(onPressed: () => Navigator.pop(context), child: const Text('Close'))],
              ),
            ),
          ),
          ListTile(
              leading: const Icon(Icons.description_outlined),
              title: const Text('Open-source licences'),
              onTap: () => showLicensePage(context: context, applicationName: 'Quick Starts')),
          ListTile(leading: const Icon(Icons.code_rounded), title: const Text('Project page'), onTap: () => openLink(context, repositoryUrl)),
        ]),
      ]),
    );
  }
}
