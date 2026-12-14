import 'package:flutter/material.dart';
import 'package:mobile_scanner/mobile_scanner.dart';

import '../links.dart';
import '../pc/client.dart';
import '../state.dart';
import 'about_screen.dart';
import 'common.dart';

class PairScreen extends StatefulWidget {
  const PairScreen(this.state, {super.key});
  final AppState state;

  @override
  State<PairScreen> createState() => _PairScreenState();
}

class _PairScreenState extends State<PairScreen> {
  bool _busy = false;
  String? _error;

  Future<void> _pair(String? text) async {
    if (text == null || text.isEmpty) return;
    final code = PairingCode.tryParse(text);
    if (code == null) {
      setState(() => _error = 'That is not a Quick Starts pairing code.');
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.state.pair(code);
    } on PcError catch (e) {
      if (mounted) setState(() => _error = e.message);
    } on Object {
      if (mounted) setState(() => _error = 'Pairing failed. Show a new code on the PC and try again.');
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _scan() async => _pair(await Navigator.of(context).push<String>(MaterialPageRoute(builder: (_) => const _ScanScreen())));

  Future<void> _paste() async => _pair(await showDialog<String>(context: context, builder: (_) => const _PasteDialog()));

  @override
  Widget build(BuildContext context) => Scaffold(
        body: SafeArea(
          child: Message(
            icon: Icons.computer_rounded,
            title: _busy ? 'Pairing' : 'Pair your PC',
            text: _error ?? widget.state.notice ?? 'Quick Starts for Windows is needed on the PC. Open it there, show the pairing code, then scan it.',
            busy: _busy,
            primary: ('Scan code', _scan),
            secondary: ('Paste code instead', _paste),
            footer: [
              const Divider(height: 32),
              TextButton.icon(
                  onPressed: () => openLink(context, windowsDownloadUrl), icon: const Icon(Icons.download_rounded), label: const Text('Get the Windows app')),
              TextButton.icon(
                  onPressed: () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => const AboutScreen())),
                  icon: const Icon(Icons.help_outline_rounded),
                  label: const Text('About & help')),
            ],
          ),
        ),
      );
}

class _ScanScreen extends StatefulWidget {
  const _ScanScreen();

  @override
  State<_ScanScreen> createState() => _ScanScreenState();
}

class _ScanScreenState extends State<_ScanScreen> {
  bool _done = false;

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Scan the code on your PC')),
        body: MobileScanner(
          onDetect: (capture) {
            final value = capture.barcodes.firstOrNull?.rawValue;
            if (_done || value == null || PairingCode.tryParse(value) == null) return;
            _done = true; // the camera reports the same code many times
            Navigator.of(context).pop(value);
          },
          errorBuilder: (context, error) => const Message(
            icon: Icons.no_photography_rounded,
            title: 'Camera unavailable',
            text: 'Allow camera access in Android settings, or go back and paste the code instead.',
          ),
        ),
      );
}

class _PasteDialog extends StatefulWidget {
  const _PasteDialog();

  @override
  State<_PasteDialog> createState() => _PasteDialogState();
}

class _PasteDialogState extends State<_PasteDialog> {
  final _controller = TextEditingController();

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => AlertDialog(
        title: const Text('Paste pairing code'),
        content: TextField(
          controller: _controller,
          autofocus: true,
          minLines: 3,
          maxLines: 6,
          decoration: const InputDecoration(labelText: 'Code copied from the PC'),
        ),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context), child: const Text('Cancel')),
          FilledButton(onPressed: () => Navigator.pop(context, _controller.text), child: const Text('Pair')),
        ],
      );
}
