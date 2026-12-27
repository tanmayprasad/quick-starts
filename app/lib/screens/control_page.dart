import 'dart:math' as math;
import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/semantics.dart';

import '../pc/client.dart';
import '../pc/control_channel.dart';
import '../pc/haptics.dart';
import '../pc/pad.dart';
import '../pc/layout.dart';
import '../pc/shortcuts.dart';
import '../state.dart';
import 'apps_page.dart';
import 'common.dart';
import 'settings_screen.dart';

/// The phone as the PC's touchpad and keyboard. The connection exists only while this screen is open.
class ControlPage extends StatefulWidget {
  const ControlPage(this.state, {super.key, required this.onWake});
  final AppState state;
  final VoidCallback onWake;

  @override
  State<ControlPage> createState() => _ControlPageState();
}

/// Sends the pad's actions to whichever connection is open now, and drops them when there is none.
class _Route implements PadSink, KeySink {
  _Route(this.channel);
  final ControlChannel? Function() channel;
  @override
  void move(int dx, int dy) => channel()?.move(dx, dy);
  @override
  void button(String button, bool down) => channel()?.button(button, down);
  @override
  void scroll(int x, int y) => channel()?.scroll(x, y);
  @override
  void key(String name, bool down) => channel()?.key(name, down);
}

class _ControlPageState extends State<ControlPage> with WidgetsBindingObserver {
  ControlChannel? _channel;
  PcError? _error;
  bool _connecting = true;
  bool _lost = false;
  bool _locked = false;
  final Set<String> _sticky = {};
  final _typed = TextEditingController(text: _sentinel);
  final _focus = FocusNode();

  // The hidden field always holds one space, so that Backspace (which would delete it) can be seen.
  static const _sentinel = ' ';

  late final Haptics _haptics = Haptics(widget.state.control.haptics);
  late final _Route _route = _Route(() => _channel);
  late final PadController _pad = PadController(
    sink: _route,
    haptics: _haptics,
  );
  late final WindowScrubber _scrubber = WindowScrubber(
    keys: _route,
    haptics: _haptics,
  );

  AppState get state => widget.state;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    // The keyboard button says Show or Hide by whether the keyboard's field has focus.
    _focus.addListener(() {
      if (mounted) setState(() {});
    });
    _connect();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState lifecycle) {
    if (lifecycle == AppLifecycleState.resumed) {
      if (_channel == null && !_connecting) _connect();
    } else if (lifecycle == AppLifecycleState.paused ||
        lifecycle == AppLifecycleState.hidden) {
      // Nothing may stay pressed on the PC while the phone is not in hand.
      _letGo();
      _drop();
    }
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _letGo();
    _channel?.close();
    _typed.dispose();
    _focus.dispose();
    super.dispose();
  }

  /// Lets go of a held button and of Alt, if the Windows strip has it.
  void _letGo() {
    _pad.releaseAll();
    _scrubber.end();
  }

  void _drop() {
    _channel?.close();
    _channel = null;
    _sticky.clear();
    if (mounted) setState(() {});
  }

  Future<void> _connect() async {
    setState(() {
      _connecting = true;
      _error = null;
      _lost = false;
    });
    try {
      final channel = await state.openControl();
      if (!mounted) {
        channel.close();
        return;
      }
      _channel = channel;
      unawaited(
        channel.done.then((_) {
          if (mounted && _channel == channel) {
            _pad.releaseAll();
            _scrubber.end();
            setState(() {
              _channel = null;
              _lost = true;
            });
          }
        }),
      );
      setState(() => _connecting = false);
    } on PcError catch (e) {
      if (mounted) {
        setState(() {
          _connecting = false;
          _error = e;
        });
      }
    }
  }

  // --- keys -------------------------------------------------------------------------------------------------------

  /// A key from the bar. With modifiers held down on screen, it goes as one shortcut and they are let go.
  void _press(String name) {
    final channel = _channel;
    if (channel == null) return;
    if (_sticky.isEmpty) {
      channel.key(name, true);
      channel.key(name, false);
    } else {
      channel.shortcut([
        for (final m in modifierKeys)
          if (_sticky.contains(m)) m,
        name,
      ]);
      setState(_sticky.clear);
    }
  }

  void _runShortcut(Shortcut shortcut) {
    // A single step goes out at once; several run in order, and stop if the connection drops.
    runShortcut(shortcut, () => _channel);
    _haptics.fire(HapticKind.click);
  }

  /// What the phone's keyboard produced, as seen in the hidden field.
  void _onTyped(String value) {
    if (value.isEmpty) {
      _press('Backspace');
    } else if (value.length > _sentinel.length) {
      final typed = value.substring(_sentinel.length);
      if (_sticky.isNotEmpty &&
          typed.length == 1 &&
          RegExp(r'^[a-zA-Z0-9]$').hasMatch(typed)) {
        _press(typed.toUpperCase());
      } else {
        _channel?.text(typed);
      }
    }
    _typed.value = const TextEditingValue(
      text: _sentinel,
      selection: TextSelection.collapsed(offset: 1),
    );
  }

  // --- screen -----------------------------------------------------------------------------------------------------

  @override
  Widget build(BuildContext context) {
    final prefs = state.control;
    // Read on every build, so a change in the settings applies at once.
    _haptics.settings = prefs.haptics;
    _scrubber.step = prefs.windowStep;
    _pad
      ..settings = prefs.pad
      ..guard = TouchGuard(
        palm: prefs.palmRejection,
        edge: prefs.edgeGuard,
        screenWidth: MediaQuery.sizeOf(context).width,
      );
    // With the keyboard up there is little room: the PC's name and status give way to the pad and the two bars.
    // The page's own MediaQuery has the keyboard taken out (the Scaffold already made room for it), so ask the window.
    final keyboardUp = View.of(context).viewInsets.bottom > 0;
    final connected =
        _channel != null && linkMessage(state, widget.onWake) == null;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (!(keyboardUp && connected)) PcHeader(state),
        Expanded(
          child:
              linkMessage(state, widget.onWake) ?? _body(context, keyboardUp),
        ),
        // Outside the layout above, which changes shape when the keyboard shrinks the screen: a field that moved with
        // it would be rebuilt, lose its focus, and close the keyboard at once.
        if (_channel != null) _hiddenField(),
      ],
    );
  }

  /// The field that receives the phone keyboard's typing. Invisible, and not in the way of anything.
  Widget _hiddenField() => SizedBox(
    width: 1,
    height: 1,
    child: ExcludeSemantics(
      child: Opacity(
        opacity: 0,
        child: TextField(
          controller: _typed,
          focusNode: _focus,
          keyboardType: TextInputType.multiline,
          maxLines: null,
          autocorrect: false,
          enableSuggestions: false,
          enableIMEPersonalizedLearning: false,
          onChanged: _onTyped,
          onTapOutside: (_) {},
        ),
      ),
    ),
  );

  Widget _body(BuildContext context, bool keyboardUp) {
    final name = state.pc!.name;
    if (_connecting) {
      return Message(
        icon: Icons.mouse_rounded,
        title: 'Connecting',
        text: 'Opening Control on $name.',
        busy: true,
      );
    }
    if (_error != null) {
      final off = _error!.code == 'controlOff';
      return Message(
        icon: off ? Icons.mouse_outlined : Icons.link_off_rounded,
        title: off ? 'Control is off on $name' : 'Control is not available',
        text: off
            ? 'Turn on Allow the mouse and keyboard in the Quick Starts window (Settings), or from its tray icon, on $name.'
            : _error!.message,
        primary: ('Try again', _connect),
      );
    }
    if (_channel == null) {
      return Message(
        icon: Icons.link_off_rounded,
        title: _lost ? 'Connection lost' : 'Not connected',
        text: _lost
            ? 'Control was closed, or $name stopped answering.'
            : 'Control closes when the app is not on screen.',
        primary: ('Reconnect', _connect),
      );
    }
    return _controls(context, keyboardUp);
  }

  void _toggleKeyboard() => _focus.hasFocus ? _focus.unfocus() : _focus.requestFocus();

  /// The key bar's chips: what the user switched on at the PC. Sticky modifiers are toggles, keys and shortcuts are buttons.
  Widget _keyChips() {
    Widget item(Shortcut s) {
      if (s.isSticky) {
        final key = s.keys.first;
        return FilterChip(
          label: Text(s.label),
          selected: _sticky.contains(key),
          tooltip: '${s.label}, stays down until the next key',
          onSelected: (on) => setState(() => on ? _sticky.add(key) : _sticky.remove(key)),
        );
      }
      return ActionChip(
        label: Text(s.label),
        tooltip: s.isKey ? '${s.label}, ${s.keys.first}' : s.isSequence ? '${s.label}, ${s.allSteps.length} steps: ${s.combo}' : '${s.label}, ${s.combo}',
        onPressed: () => s.isKey ? _press(s.keys.first) : _runShortcut(s),
      );
    }

    return state.shortcuts.isEmpty
        ? const SizedBox.shrink()
        : SingleChildScrollView(
            scrollDirection: Axis.horizontal,
            child: Row(children: [for (final s in state.shortcuts) Padding(padding: const EdgeInsets.only(right: 8), child: item(s))]),
          );
  }

  /// One panel of the grid the user arranged on the PC. The key names the panel, so tests can find its whole box.
  Widget _panel(LayoutPanel p, {required bool hasKeyboardPanel}) =>
      KeyedSubtree(key: ValueKey('panel-${p.id}'), child: _panelBody(p, hasKeyboardPanel: hasKeyboardPanel));

  Widget _panelBody(LayoutPanel p, {required bool hasKeyboardPanel}) {
    switch (p.id) {
      case 'pad':
        return _Pad(pad: _pad, locked: _locked, channel: () => _channel);
      case 'scroll':
        return _ScrollStrip(pad: _pad, channel: () => _channel);
      case 'windows':
        return _WindowBar(scrubber: _scrubber, channel: () => _channel);
      case 'left':
        return _ClickButton(label: 'Left click', button: 'l', pad: _pad);
      case 'right':
        return _ClickButton(label: 'Right click', button: 'r', pad: _pad);
      case 'keys':
        // With no Keyboard panel on the grid, a small keyboard button stays at the end of the bar so the keyboard can always be opened.
        return Row(children: [
          Expanded(child: _keyChips()),
          if (!hasKeyboardPanel) ...[
            const SizedBox(width: 4),
            IconButton.filledTonal(
              tooltip: _focus.hasFocus ? 'Hide keyboard' : 'Show keyboard',
              icon: Icon(_focus.hasFocus ? Icons.keyboard_hide_rounded : Icons.keyboard_rounded),
              onPressed: _toggleKeyboard,
            ),
          ],
        ]);
      case 'keyboard':
        return Tooltip(
          message: _focus.hasFocus ? 'Hide keyboard' : 'Show keyboard',
          child: SizedBox.expand(
            child: FilledButton.tonalIcon(
              onPressed: _toggleKeyboard,
              icon: Icon(_focus.hasFocus ? Icons.keyboard_hide_rounded : Icons.keyboard_rounded),
              label: Text(_focus.hasFocus ? 'Hide keyboard' : 'Keyboard', maxLines: 1, overflow: TextOverflow.ellipsis),
              style: FilledButton.styleFrom(shape: const StadiumBorder(), padding: const EdgeInsets.symmetric(horizontal: 12)),
            ),
          ),
        );
      case 'lock':
        return Center(
          child: IconButton.filledTonal(
            tooltip: _locked ? 'Unlock touchpad' : 'Lock touchpad',
            icon: Icon(_locked ? Icons.lock_rounded : Icons.lock_open_rounded),
            onPressed: () => setState(() => _pad.locked = _locked = !_locked),
          ),
        );
      case 'settings':
        return Center(
          child: IconButton.filledTonal(
            tooltip: 'Settings',
            icon: const Icon(Icons.settings_rounded),
            onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => SettingsScreen(state))),
          ),
        );
    }
    return const SizedBox.shrink();
  }

  /// The sideways arrangement: touchpad and scroll bar on the left, every other panel in the order of the user's layout in two
  /// columns on the right (the Windows bar across both). Nothing scrolls; the user's portrait layout is not changed.
  Widget _landscape(BoxConstraints constraints, ControlLayout layout, bool hasKeyboardPanel) {
    const gap = 8.0;
    final others = [for (final p in layout.panels) if (p.id != 'pad' && p.id != 'scroll') p]..sort((a, b) => a.y != b.y ? a.y.compareTo(b.y) : a.x.compareTo(b.x));
    final rows = <List<LayoutPanel>>[];
    LayoutPanel? pending;
    for (final p in others) {
      if (p.id == 'windows') {
        if (pending != null) rows.add([pending]);
        pending = null;
        rows.add([p]);
      } else if (pending == null) {
        pending = p;
      } else {
        rows.add([pending, p]);
        pending = null;
      }
    }
    if (pending != null) rows.add([pending]);

    // The page is laid out under the floating bar, so its height (and the gesture bar's) is left clear at the bottom.
    final bottom = MediaQuery.paddingOf(context).bottom;
    final height = constraints.maxHeight - (bottom + 4);
    // A row never gets shorter than a finger needs; when the rows do not fit (a very short screen or huge text) the column scrolls.
    final rowH = rows.isEmpty ? 0.0 : math.max(44.0, (height - (rows.length - 1) * gap) / rows.length);
    final rowsHeight = rows.isEmpty ? 0.0 : rows.length * rowH + (rows.length - 1) * gap;
    final hasScroll = layout.has('scroll');
    final rightRows = rows.isEmpty
        ? const SizedBox.shrink()
        : Column(children: [
            for (var i = 0; i < rows.length; i++) ...[
              if (i > 0) const SizedBox(height: gap),
              SizedBox(
                height: rowH,
                child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                  for (var j = 0; j < rows[i].length; j++) ...[
                    if (j > 0) const SizedBox(width: gap),
                    Expanded(child: _panel(rows[i][j], hasKeyboardPanel: hasKeyboardPanel)),
                  ],
                ]),
              ),
            ],
          ]);
    final right = rowsHeight > height ? SingleChildScrollView(child: rightRows) : rightRows;
    return Padding(
      padding: EdgeInsets.fromLTRB(24, 0, 24, bottom + 4),
      child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
        Expanded(flex: 3, child: _panel(layout.of('pad')!, hasKeyboardPanel: hasKeyboardPanel)),
        if (hasScroll) ...[
          const SizedBox(width: gap),
          SizedBox(width: 56, child: _panel(layout.of('scroll')!, hasKeyboardPanel: hasKeyboardPanel)),
        ],
        if (rows.isNotEmpty) ...[
          const SizedBox(width: gap),
          Expanded(flex: 2, child: right),
        ],
      ]),
    );
  }

  /// The grid: columns share the width; the rows that hold the touchpad share the height that is left, and every other row is
  /// one fixed height. While the keyboard is up the key bar's row moves to the bottom, just above the keys.
  Widget _controls(BuildContext context, bool keyboardUp) {
    final layout = state.layout;
    final bottom = MediaQuery.paddingOf(context).bottom;
    final scale = MediaQuery.textScalerOf(context).scale(14) / 14;
    // The finer grid pays the gap between rows many more times, so it is smaller there.
    final fine = layout.gridRows > layoutRows;
    final gap = fine ? 4.0 : 8.0;
    // A row of the first grid is 52 tall; on the finer grid a row is half of that, since panels are at least 2 rows tall.
    final fixedRow = (layout.gridRows > layoutRows ? 26.0 : 52.0) + ((scale - 1).clamp(0.0, 1.0)) * (layout.gridRows > layoutRows ? 8 : 16);
    final hasKeyboardPanel = layout.has('keyboard');

    return LayoutBuilder(
      builder: (context, constraints) {
        // Held sideways the screen is short and wide: the portrait grid cannot fit without scrolling, so the touchpad (with its
        // scroll bar) takes the left and the other panels flow in two columns on the right. The keyboard-up case keeps the grid.
        if (constraints.maxWidth > constraints.maxHeight * 1.3 && !keyboardUp) {
          return _landscape(constraints, layout, hasKeyboardPanel);
        }
        final rows = layout.rows;
        final order = layout.rowOrder(keyboardUp: keyboardUp);
        final padRows = [for (var r = 0; r < rows; r++) if (layout.rowGrows(r)) r];
        final available = constraints.maxHeight - (keyboardUp ? 4 : bottom + 4);
        final fixedTotal = (rows - padRows.length) * fixedRow + (rows - 1) * gap;
        // Large text or a small screen: when the touchpad would be squeezed, the page scrolls instead (never with the keyboard up).
        final minPadRow = fine ? 20.0 : 40.0;
        var padRowH = padRows.isEmpty ? 0.0 : (available - fixedTotal) / padRows.length;
        final scrolls = !keyboardUp && padRows.isNotEmpty && padRowH < minPadRow;
        if (scrolls) padRowH = fine ? 28 : 48;
        if (padRowH < (fine ? 12 : 24)) padRowH = fine ? 12 : 24;
        final heights = [for (var r = 0; r < rows; r++) padRows.contains(r) ? padRowH : fixedRow];
        final tops = List<double>.filled(rows, 0);
        var y = 0.0;
        for (final r in order) {
          tops[r] = y;
          y += heights[r] + gap;
        }
        final total = y - gap;
        const sideMargin = 24.0;   // the pad sits clear of the screen's edges, where a gripping hand lies
        final width = constraints.maxWidth - 2 * sideMargin;
        final colW = (width - (layout.columns - 1) * gap) / layout.columns;

        final grid = SizedBox(
          width: width,
          height: total,
          child: Stack(children: [
            for (final p in layout.panels)
              () {
                final last = p.y + p.h - 1;
                final top = tops[p.y];
                final bottomEdge = tops[last] + heights[last];
                return Positioned(
                  left: p.x * (colW + gap),
                  width: p.w * colW + (p.w - 1) * gap,
                  top: top,
                  height: (bottomEdge - top).clamp(0.0, double.infinity),
                  child: _panel(p, hasKeyboardPanel: hasKeyboardPanel),
                );
              }(),
          ]),
        );
        final content = Padding(
          padding: EdgeInsets.only(bottom: keyboardUp ? 4 : bottom + 4),
          child: grid,
        );
        // The pad sits clear of the screen's edges, where a gripping hand lies.
        return Padding(
          padding: const EdgeInsets.symmetric(horizontal: sideMargin),
          child: scrolls ? SingleChildScrollView(child: content) : Align(alignment: Alignment.topCenter, child: content),
        );
      },
    );
  }
}

/// The touchpad: raw touches go to the controller, which decides what they mean.
class _Pad extends StatelessWidget {
  const _Pad({required this.pad, required this.locked, required this.channel});
  final PadController pad;
  final bool locked;
  final ControlChannel? Function() channel;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Semantics(
      container: true,
      label: locked ? 'Touchpad, locked' : 'Touchpad',
      hint: 'Move one finger to move the pointer. Tap to click. Two fingers scroll.',
      onTap: locked ? null : () => _tap('l'),
      customSemanticsActions: locked
          ? const {}
          : {
              const CustomSemanticsAction(label: 'Left click'): () => _tap('l'),
              const CustomSemanticsAction(label: 'Right click'): () =>
                  _tap('r'),
              const CustomSemanticsAction(label: 'Scroll up'): () =>
                  channel()?.scroll(0, -240),
              const CustomSemanticsAction(label: 'Scroll down'): () =>
                  channel()?.scroll(0, 240),
            },
      child: ExcludeSemantics(
        child: Listener(
          behavior: HitTestBehavior.opaque,
          onPointerDown: (e) => pad.down(
            e.pointer,
            e.position,
            e.timeStamp,
            radius: e.radiusMajor,
          ),
          onPointerMove: (e) => pad.move(e.pointer, e.position, e.timeStamp),
          onPointerUp: (e) => pad.up(e.pointer, e.timeStamp),
          onPointerCancel: (e) => pad.cancel(e.pointer),
          child: DecoratedBox(
            decoration: BoxDecoration(
              color: theme.colorScheme.surfaceContainer,
              borderRadius: BorderRadius.circular(24),
              border: Border.all(color: theme.colorScheme.outlineVariant),
            ),
            child: Center(
              // Scales the hint down rather than overflowing when the text is large and the pad is short.
              child: FittedBox(
                fit: BoxFit.scaleDown,
                child: Column(
                  mainAxisSize: MainAxisSize.min,
                  children: [
                    Icon(
                      locked ? Icons.lock_rounded : Icons.mouse_rounded,
                      size: 36,
                      color: theme.colorScheme.onSurfaceVariant,
                    ),
                    const SizedBox(height: 8),
                    Text(
                      locked ? 'Locked' : 'Move with one finger',
                      style: theme.textTheme.bodyLarge,
                    ),
                    if (!locked)
                      Padding(
                        padding: const EdgeInsets.fromLTRB(24, 4, 24, 0),
                        child: Text(
                          'Tap to click, two fingers to scroll,\ntap then touch and move to drag',
                          textAlign: TextAlign.center,
                          style: theme.textTheme.bodySmall?.copyWith(
                            color: theme.colorScheme.onSurfaceVariant,
                          ),
                        ),
                      ),
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }

  void _tap(String button) {
    pad.pressButton(button, true);
    pad.pressButton(button, false);
  }
}

/// A strip beside the pad for scrolling with one finger, for anyone who finds two-finger scrolling awkward.
class _ScrollStrip extends StatelessWidget {
  const _ScrollStrip({required this.pad, required this.channel});
  final PadController pad;
  final ControlChannel? Function() channel;

  @override
  Widget build(BuildContext context) => _Strip(
    label: 'Scroll strip',
    hint: 'Slide a finger up or down to scroll',
    text: 'Scroll',
    top: Icons.keyboard_arrow_up_rounded,
    bottom: Icons.keyboard_arrow_down_rounded,
    actions: {
      const CustomSemanticsAction(label: 'Scroll up'): () =>
          channel()?.scroll(0, -240),
      const CustomSemanticsAction(label: 'Scroll down'): () =>
          channel()?.scroll(0, 240),
    },
    onDrag: (dy) => pad.stripScroll(dy),
  );
}

/// A bar under the pad for switching windows: slide right for the next one, left for the previous one. Windows' own
/// switcher shows on the PC; lifting the finger picks the window that is selected.
class _WindowBar extends StatelessWidget {
  const _WindowBar({required this.scrubber, required this.channel});
  final WindowScrubber scrubber;
  final ControlChannel? Function() channel;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Semantics(
      label: 'Window switcher',
      hint: 'Slide a finger right for the next window, left for the previous one. Lift to switch.',
      customSemanticsActions: {
        const CustomSemanticsAction(label: 'Next window'): () => channel()?.shortcut(['Alt', 'Tab']),
        const CustomSemanticsAction(label: 'Previous window'): () => channel()?.shortcut(['Alt', 'Shift', 'Tab']),
      },
      child: ExcludeSemantics(
        child: GestureDetector(
          onHorizontalDragStart: (_) => scrubber.start(),
          onHorizontalDragUpdate: (d) => scrubber.update(d.delta.dx),
          onHorizontalDragEnd: (_) => scrubber.end(),
          onHorizontalDragCancel: scrubber.end,
          child: Container(
            decoration: BoxDecoration(
              color: theme.colorScheme.surfaceContainer,
              borderRadius: BorderRadius.circular(24),
              border: Border.all(color: theme.colorScheme.outlineVariant),
            ),
            child: Row(mainAxisAlignment: MainAxisAlignment.spaceBetween, children: [
              const Padding(padding: EdgeInsets.only(left: 12), child: Icon(Icons.keyboard_arrow_left_rounded)),
              Flexible(child: Text('Windows', maxLines: 1, overflow: TextOverflow.fade, softWrap: false, style: theme.textTheme.bodySmall?.copyWith(color: theme.colorScheme.onSurfaceVariant))),
              const Padding(padding: EdgeInsets.only(right: 12), child: Icon(Icons.keyboard_arrow_right_rounded)),
            ]),
          ),
        ),
      ),
    );
  }
}

class _Strip extends StatelessWidget {
  const _Strip({
    required this.label,
    required this.hint,
    required this.text,
    required this.top,
    required this.bottom,
    required this.actions,
    required this.onDrag,
  });
  final String label, hint, text;
  final IconData top, bottom;
  final Map<CustomSemanticsAction, VoidCallback> actions;
  final void Function(double dy) onDrag;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Semantics(
      label: label,
      hint: hint,
      customSemanticsActions: actions,
      child: ExcludeSemantics(
        child: GestureDetector(
          onVerticalDragUpdate: (d) => onDrag(d.delta.dy),
          child: Container(
            decoration: BoxDecoration(
              color: theme.colorScheme.surfaceContainer,
              borderRadius: BorderRadius.circular(24),
              border: Border.all(color: theme.colorScheme.outlineVariant),
            ),
            child: Column(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Padding(
                  padding: const EdgeInsets.only(top: 12),
                  child: Icon(top),
                ),
                Flexible(
                  child: RotatedBox(
                    quarterTurns: 3,
                    child: Text(
                      text,
                      maxLines: 1,
                      overflow: TextOverflow.fade,
                      softWrap: false,
                      style: theme.textTheme.bodySmall?.copyWith(
                        color: theme.colorScheme.onSurfaceVariant,
                      ),
                    ),
                  ),
                ),
                Padding(
                  padding: const EdgeInsets.only(bottom: 12),
                  child: Icon(bottom),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// Holds the button down for as long as the thumb is on it, so it can drag too.
class _ClickButton extends StatelessWidget {
  const _ClickButton({
    required this.label,
    required this.button,
    required this.pad,
  });
  final String label, button;
  final PadController pad;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Semantics(
      button: true,
      label: label,
      excludeSemantics: true,
      onTap: () {
        pad.pressButton(button, true);
        pad.pressButton(button, false);
      },
      child: GestureDetector(
        onTapDown: (_) => pad.pressButton(button, true),
        onTapUp: (_) => pad.pressButton(button, false),
        onTapCancel: () => pad.pressButton(button, false),
        child: Container(
          alignment: Alignment.center,
          decoration: BoxDecoration(
            color: theme.colorScheme.surfaceContainerHighest,
            borderRadius: BorderRadius.circular(26),
            border: Border.all(color: theme.colorScheme.outlineVariant),
          ),
          child: Text(label, style: theme.textTheme.labelLarge),
        ),
      ),
    );
  }
}
