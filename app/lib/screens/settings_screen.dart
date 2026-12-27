import 'package:flutter/material.dart';

import '../pc/control.dart';
import '../pc/haptics.dart';
import '../pc/pad.dart' show Acceleration;
import '../state.dart';

/// The app's settings: one page, a few sections, each setting beside its control. Everything is saved at once, on this
/// phone only. Reached from the menu, from search, and from the Control screen.
class SettingsScreen extends StatefulWidget {
  const SettingsScreen(this.state, {super.key});
  final AppState state;

  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  AppState get state => widget.state;
  ControlPrefs get prefs => state.control;

  void _change(ControlPrefs next) => state.setControl(next);

  /// Plays the effect now, so a haptic setting is felt as it is chosen.
  /// Every kind is played whatever its own switch says: this is for feeling the effect, not for the pad.
  void _feel(HapticSettings settings, HapticKind kind) => Haptics(settings.copyWith(touch: true, moveTicks: true, scrollTicks: true)).fire(kind);

  /// A run of ticks at the chosen spacing, as a finger moving across the pad at a steady pace would make.
  Future<void> _sweep(HapticSettings settings) async {
    final player = Haptics(settings.copyWith(moveTicks: true));
    final gap = Duration(milliseconds: (settings.spacing.moveDistance * 2.2).round());   // about 450 dp a second
    for (var i = 0; i < 12 && mounted; i++) {
      player.fire(HapticKind.move);
      await Future<void>.delayed(gap);
    }
  }

  Future<void> _reset() async {
    final sure = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('Restore the original settings?'),
        content: const Text('Everything on this page goes back to how it was when you installed the app.'),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Cancel')),
          FilledButton(onPressed: () => Navigator.pop(context, true), child: const Text('Restore')),
        ],
      ),
    );
    if (sure == true) _change(const ControlPrefs());
  }

  @override
  Widget build(BuildContext context) => ListenableBuilder(
        listenable: state,
        builder: (context, _) {
          final theme = Theme.of(context);
          final haptics = prefs.haptics;
          return Scaffold(
            appBar: AppBar(title: const Text('Settings')),
            body: ListView(
              padding: EdgeInsets.fromLTRB(0, 0, 0, 24 + MediaQuery.paddingOf(context).bottom),
              children: [
                const _Heading('Touchpad'),
                ListTile(
                  title: const Text('Pointer speed'),
                  trailing: Text('${prefs.speed.toStringAsFixed(1)}×', style: theme.textTheme.bodyLarge),
                  subtitle: Column(children: [
                    Slider(
                      value: prefs.speed,
                      min: 0.5,
                      max: 3,
                      divisions: 10,
                      label: '${prefs.speed.toStringAsFixed(1)}×',
                      semanticFormatterCallback: (v) => '${v.toStringAsFixed(1)} times',
                      onChanged: (v) => _change(prefs.copyWith(speed: v)),
                    ),
                    SizedBox(
                      width: double.infinity,
                      child: Wrap(alignment: WrapAlignment.spaceBetween, children: [
                        Text('Slower', style: theme.textTheme.bodySmall),
                        Text('Faster', style: theme.textTheme.bodySmall),
                      ]),
                    ),
                  ]),
                ),
                ListTile(
                  title: const Text('Pointer acceleration'),
                  subtitle: Padding(
                    padding: const EdgeInsets.only(top: 8),
                    child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                      SizedBox(
                        width: double.infinity,
                        child: SegmentedButton<Acceleration>(
                          showSelectedIcon: false,
                          segments: [for (final a in Acceleration.values) ButtonSegment(value: a, label: Text(a.label))],
                          selected: {prefs.acceleration},
                          onSelectionChanged: (s) => _change(prefs.copyWith(acceleration: s.first)),
                        ),
                      ),
                      const SizedBox(height: 6),
                      Text('Faster swipes go further. Off keeps one steady speed.', style: theme.textTheme.bodySmall),
                    ]),
                  ),
                ),
                SwitchListTile(
                  title: const Text('Tap to click'),
                  subtitle: const Text('One finger clicks, two fingers right-click'),
                  value: prefs.tapToClick,
                  onChanged: (v) => _change(prefs.copyWith(tapToClick: v)),
                ),
                SwitchListTile(
                  title: const Text('Natural scrolling'),
                  subtitle: const Text('The page follows your fingers'),
                  value: prefs.naturalScroll,
                  onChanged: (v) => _change(prefs.copyWith(naturalScroll: v)),
                ),
                ListTile(
                  title: const Text('Scroll sensitivity'),
                  trailing: Text('${prefs.scrollSpeed.toStringAsFixed(1)}×', style: theme.textTheme.bodyLarge),
                  subtitle: Column(children: [
                    Slider(
                      value: prefs.scrollSpeed,
                      min: 0.5,
                      max: 3,
                      divisions: 10,
                      label: '${prefs.scrollSpeed.toStringAsFixed(1)}×',
                      semanticFormatterCallback: (v) => '${v.toStringAsFixed(1)} times',
                      onChanged: (v) => _change(prefs.copyWith(scrollSpeed: v)),
                    ),
                    SizedBox(
                      width: double.infinity,
                      child: Wrap(alignment: WrapAlignment.spaceBetween, children: [
                        Text('Slower', style: theme.textTheme.bodySmall),
                        Text('Faster', style: theme.textTheme.bodySmall),
                      ]),
                    ),
                  ]),
                ),
                SwitchListTile(
                  title: const Text('Ignore palms'),
                  subtitle: const Text('Large touches and stray late fingers'),
                  value: prefs.palmRejection,
                  onChanged: (v) => _change(prefs.copyWith(palmRejection: v)),
                ),
                SwitchListTile(
                  title: const Text('Ignore the screen edges'),
                  subtitle: const Text('Where you hold the phone'),
                  value: prefs.edgeGuard,
                  onChanged: (v) => _change(prefs.copyWith(edgeGuard: v)),
                ),
                const _Heading('Window switching'),
                const ListTile(
                  leading: Icon(Icons.info_outline_rounded),
                  title: Text('The Windows bar is placed on the PC'),
                  subtitle: Text('Choose where it goes, or leave it out, in Quick Starts on the PC (Control, Layout).'),
                ),
                ListTile(
                  title: const Text('Windows bar sensitivity'),
                  isThreeLine: false,
                  trailing: Text('${prefs.windowSensitivity.toStringAsFixed(1)}×', style: theme.textTheme.bodyLarge),
                  subtitle: Column(children: [
                    Slider(
                      value: prefs.windowSensitivity,
                      min: 0.5,
                      max: 2,
                      divisions: 6,
                      label: '${prefs.windowSensitivity.toStringAsFixed(1)}×',
                      semanticFormatterCallback: (v) => '${v.toStringAsFixed(1)} times',
                      onChanged: (v) => _change(prefs.copyWith(windowSensitivity: v)),
                    ),
                    SizedBox(
                      width: double.infinity,
                      child: Wrap(alignment: WrapAlignment.spaceBetween, children: [
                        Text('Slower', style: theme.textTheme.bodySmall),
                        Text('Faster', style: theme.textTheme.bodySmall),
                      ]),
                    ),
                  ]),
                ),
                const _Heading('Haptic feedback'),
                SwitchListTile(
                  title: const Text('Vibrate on the touchpad'),
                  subtitle: const Text('The pad answers your finger, like a trackpad that clicks'),
                  value: haptics.enabled,
                  onChanged: (v) {
                    final next = haptics.copyWith(enabled: v);
                    _change(prefs.copyWith(haptics: next));
                    _feel(next, HapticKind.click);
                  },
                ),
                ListTile(
                  enabled: haptics.enabled,
                  title: const Text('Strength'),
                  subtitle: Padding(
                    padding: const EdgeInsets.only(top: 8),
                    child: SizedBox(
                      width: double.infinity,
                      child: SegmentedButton<bool>(
                        showSelectedIcon: false,
                        segments: const [ButtonSegment(value: false, label: Text('Light')), ButtonSegment(value: true, label: Text('Strong'))],
                        selected: {haptics.strong},
                        onSelectionChanged: haptics.enabled
                            ? (s) {
                                final next = haptics.copyWith(strong: s.first);
                                _change(prefs.copyWith(haptics: next));
                                _feel(next, HapticKind.click);   // so you can compare them
                              }
                            : null,
                      ),
                    ),
                  ),
                ),
                SwitchListTile(
                  title: const Text('Feel touch'),
                  subtitle: const Text('A tick when a finger lands on the pad'),
                  value: haptics.touch,
                  onChanged: haptics.enabled ? (v) => _change(prefs.copyWith(haptics: haptics.copyWith(touch: v))) : null,
                ),
                SwitchListTile(
                  title: const Text('Feel movement'),
                  subtitle: const Text('Soft ticks as your finger moves the pointer'),
                  value: haptics.moveTicks,
                  onChanged: haptics.enabled ? (v) => _change(prefs.copyWith(haptics: haptics.copyWith(moveTicks: v))) : null,
                ),
                SwitchListTile(
                  title: const Text('Feel scrolling'),
                  subtitle: const Text('Ticks while you scroll or step through windows'),
                  value: haptics.scrollTicks,
                  onChanged: haptics.enabled ? (v) => _change(prefs.copyWith(haptics: haptics.copyWith(scrollTicks: v))) : null,
                ),
                ListTile(
                  enabled: haptics.enabled,
                  title: const Text('Tick spacing'),
                  subtitle: Padding(
                    padding: const EdgeInsets.only(top: 8),
                    child: SizedBox(
                      width: double.infinity,
                      child: SegmentedButton<TickSpacing>(
                        showSelectedIcon: false,
                        segments: [for (final v in TickSpacing.values) ButtonSegment(value: v, label: Text(v.label))],
                        selected: {haptics.spacing},
                        onSelectionChanged: haptics.enabled
                            ? (s) {
                                final next = haptics.copyWith(spacing: s.first);
                                _change(prefs.copyWith(haptics: next));
                                _sweep(next);   // so the spacing is felt as it is chosen
                              }
                            : null,
                      ),
                    ),
                  ),
                ),
                ListTile(
                  enabled: haptics.enabled,
                  title: const Text('Try it'),
                  subtitle: Padding(
                    padding: const EdgeInsets.only(top: 8),
                    child: Wrap(spacing: 8, runSpacing: 8, children: [
                      for (final (label, kind) in const [
                        ('Touch', HapticKind.touch),
                        ('Click', HapticKind.click),
                        ('Right click', HapticKind.rightClick),
                        ('Drag', HapticKind.drag),
                        ('Tick', HapticKind.tick),
                      ])
                        OutlinedButton(onPressed: haptics.enabled ? () => _feel(haptics, kind) : null, child: Text(label)),
                      OutlinedButton(onPressed: haptics.enabled ? () => _sweep(haptics) : null, child: const Text('Sweep')),
                    ]),
                  ),
                ),
                const _Heading('Key bar'),
                const ListTile(
                  leading: Icon(Icons.info_outline_rounded),
                  title: Text('The key bar is set on the PC'),
                  subtitle: Text('Open Quick Starts on the PC and choose Key bar. The phone shows what you switch on, by itself.'),
                ),
                Padding(
                  padding: const EdgeInsets.fromLTRB(16, 24, 16, 0),
                  child: OutlinedButton(onPressed: _reset, child: const Text('Restore original settings')),
                ),
              ],
            ),
          );
        },
      );
}

class _Heading extends StatelessWidget {
  const _Heading(this.text);
  final String text;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.fromLTRB(16, 24, 16, 4),
        child: Semantics(
          header: true,
          child: Text(text, style: Theme.of(context).textTheme.titleSmall?.copyWith(color: Theme.of(context).colorScheme.primary)),
        ),
      );
}
