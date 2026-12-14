import 'package:flutter/material.dart';

import 'screens/home.dart';
import 'screens/pair_screen.dart';
import 'state.dart';
import 'theme.dart';

void main() {
  // Required before load(): reading secure storage talks to Android before runApp would have set that up.
  WidgetsFlutterBinding.ensureInitialized();
  runApp(QuickStartsApp(state: AppState()..load()));
}

class QuickStartsApp extends StatefulWidget {
  const QuickStartsApp({super.key, required this.state, this.themeMode = ThemeMode.system});
  final AppState state;
  final ThemeMode themeMode;

  @override
  State<QuickStartsApp> createState() => _QuickStartsAppState();
}

class _QuickStartsAppState extends State<QuickStartsApp> {
  // Reconnect when the app comes back to the front, and watch the PC only while it is there.
  late final AppLifecycleListener _lifecycle = AppLifecycleListener(
    onResume: () {
      widget.state.refresh();
      widget.state.watch(true);
    },
    onHide: () => widget.state.watch(false),
  );

  @override
  void initState() {
    super.initState();
    _lifecycle;
    widget.state.watch(true);
  }

  @override
  void dispose() {
    widget.state.watch(false);
    _lifecycle.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => MaterialApp(
        title: 'Quick Starts',
        debugShowCheckedModeBanner: false,
        theme: appTheme(Brightness.light),
        darkTheme: appTheme(Brightness.dark),
        themeMode: widget.themeMode,
        home: ListenableBuilder(
          listenable: widget.state,
          builder: (context, _) => switch (widget.state.link) {
            PcLink.loading => const Scaffold(body: Center(child: CircularProgressIndicator())),
            PcLink.unpaired => PairScreen(widget.state),
            _ => HomeShell(widget.state),
          },
        ),
      );
}
