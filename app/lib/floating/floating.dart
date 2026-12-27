/// Floating-controls design: content is solid; only navigation and controls float and may be frosted.
/// Depends on Flutter only, and takes every colour from the theme's [ColorScheme].
library;

import 'dart:ui' show ImageFilter;

import 'package:flutter/material.dart';
import 'package:flutter/rendering.dart' show ScrollDirection;

const double kFloatingHeight = 60;

/// Put this above the app to force solid surfaces, e.g. from a "Reduce transparency" setting.
/// Android has no system flag Flutter can read for that, so the app has to offer it.
class SolidSurfaces extends InheritedWidget {
  const SolidSurfaces({super.key, required this.solid, required super.child});
  final bool solid;

  static bool of(BuildContext context) =>
      MediaQuery.highContrastOf(context) ||
      (context.dependOnInheritedWidgetOfExactType<SolidSurfaces>()?.solid ?? false);

  @override
  bool updateShouldNotify(SolidSurfaces old) => old.solid != solid;
}

/// A rounded, frosted surface with a soft shadow. Never put one inside another or behind content.
class FrostedSurface extends StatelessWidget {
  const FrostedSurface({super.key, required this.child, this.radius = kFloatingHeight / 2, this.color});
  final Widget child;
  final double radius;

  /// Fill colour; defaults to the scheme's high container.
  final Color? color;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final solid = SolidSurfaces.of(context);
    final fill = color ?? scheme.surfaceContainerHigh;
    final shape = BorderRadius.circular(radius);
    final surface = Material(
      color: solid ? fill : fill.withValues(alpha: 0.72),
      shape: RoundedRectangleBorder(borderRadius: shape, side: BorderSide(color: scheme.outlineVariant)),
      child: child,
    );
    return DecoratedBox(
      decoration: BoxDecoration(
        borderRadius: shape,
        // Outer only, so the shadow does not darken what shows through the surface.
        // No offset: an offset outer shadow leaves a visible ghost shape below the surface.
        boxShadow: const [BoxShadow(color: Color(0x33000000), blurRadius: 20, blurStyle: BlurStyle.outer)],
      ),
      child: ClipRRect(
        borderRadius: shape,
        child: solid ? surface : BackdropFilter(filter: ImageFilter.blur(sigmaX: 18, sigmaY: 18), child: surface),
      ),
    );
  }
}

class FloatingDestination {
  const FloatingDestination({required this.icon, required this.label, this.enabled = true});
  final IconData icon;
  final String label;

  /// A destination that is not built yet is shown dimmed with a "Soon" mark; tapping it calls `onDisabled`.
  final bool enabled;
}

/// Pill-shaped navigation with an optional round companion button beside it.
/// Icons only on screen; each has its label for screen readers and as a tooltip.
class FloatingNavBar extends StatelessWidget {
  const FloatingNavBar({
    super.key,
    required this.destinations,
    required this.selectedIndex,
    required this.onSelected,
    this.collapsed = false,
    this.onExpand,
    this.companion,
    this.onDisabled,
  });

  final List<FloatingDestination> destinations;
  final int selectedIndex;
  final ValueChanged<int> onSelected;

  /// Called with the index of a dimmed destination that was tapped.
  final ValueChanged<int>? onDisabled;

  /// Shows only the selected destination; tapping it calls [onExpand].
  final bool collapsed;
  final VoidCallback? onExpand;
  final Widget? companion;

  @override
  Widget build(BuildContext context) {
    final still = MediaQuery.disableAnimationsOf(context);
    return SafeArea(
      top: false,
      minimum: const EdgeInsets.fromLTRB(16, 0, 16, 16),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          Flexible(
            child: FrostedSurface(
              child: AnimatedSize(
                duration: still ? Duration.zero : const Duration(milliseconds: 200),
                curve: Curves.easeOutCubic,
                child: SizedBox(
                  height: kFloatingHeight - 2,
                  child: Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 5),
                    child: Row(mainAxisSize: MainAxisSize.min, children: [
                      for (var i = 0; i < destinations.length; i++)
                        if (!collapsed || i == selectedIndex) Flexible(child: _item(context, i)),
                    ]),
                  ),
                ),
              ),
            ),
          ),
          if (companion != null) ...[const SizedBox(width: 8), companion!],
        ],
      ),
    );
  }

  Widget _item(BuildContext context, int i) {
    final scheme = Theme.of(context).colorScheme;
    final selected = i == selectedIndex;
    final destination = destinations[i];
    final label = destination.enabled ? destination.label : '${destination.label}, coming soon';
    void tap() => collapsed ? onExpand?.call() : (destination.enabled ? onSelected(i) : onDisabled?.call(i));
    return Semantics(
      selected: selected,
      button: true,
      label: label,
      excludeSemantics: true,
      onTap: tap,
      child: Tooltip(
        message: label,
        child: InkWell(
          borderRadius: BorderRadius.circular(24),
          onTap: tap,
          child: Ink(
            width: 66,
            height: 48,
            decoration: BoxDecoration(
              color: selected ? scheme.secondaryContainer : null,
              borderRadius: BorderRadius.circular(24),
            ),
            child: Stack(clipBehavior: Clip.none, alignment: Alignment.center, children: [
              Opacity(
                opacity: destination.enabled ? 1 : 0.55,
                child: Icon(destination.icon, color: selected ? scheme.onSurface : scheme.onSurfaceVariant, size: 26),
              ),
              if (!destination.enabled)
                Positioned(
                  top: -2,
                  right: 0,
                  child: DecoratedBox(
                    decoration: BoxDecoration(color: scheme.primary, borderRadius: BorderRadius.circular(8)),
                    child: Padding(
                      padding: const EdgeInsets.symmetric(horizontal: 5, vertical: 1),
                      child: Text('Soon', textScaler: TextScaler.noScaling, style: TextStyle(fontSize: 12, height: 1.2, color: scheme.onPrimary)),
                    ),
                  ),
                ),
            ]),
          ),
        ),
      ),
    );
  }
}

/// The round button that sits beside the pill (search, add, compose).
class FloatingCompanion extends StatelessWidget {
  const FloatingCompanion({super.key, required this.icon, required this.label, required this.onPressed, this.selected = false});
  final IconData icon;
  final String label;
  final VoidCallback onPressed;

  /// Drawn in the selection colour while what it opens is showing.
  final bool selected;

  @override
  Widget build(BuildContext context) => FrostedSurface(
        color: selected ? Theme.of(context).colorScheme.secondaryContainer : null,
        child: SizedBox.square(
          dimension: kFloatingHeight - 2,
          child: IconButton(
            tooltip: label,
            onPressed: onPressed,
            icon: Icon(icon, size: 26, color: Theme.of(context).colorScheme.onSurface),
          ),
        ),
      );
}

/// A scaffold whose content runs under the floating bar. The bar shrinks while scrolling down and returns on
/// scrolling up. Scroll views in [body] get the bar's height as bottom padding from [MediaQuery]; a scroll view
/// that sets its own `padding` must add `MediaQuery.paddingOf(context).bottom` itself.
class FloatingScaffold extends StatefulWidget {
  const FloatingScaffold({
    super.key,
    required this.body,
    required this.destinations,
    required this.selectedIndex,
    required this.onSelected,
    this.companion,
    this.onDisabled,
    this.drawer,
  });

  final Widget body;
  final ValueChanged<int>? onDisabled;

  /// Opened by the app's own menu button. It has no edge swipe, which would fight Android's back gesture.
  final Widget? drawer;
  final List<FloatingDestination> destinations;
  final int selectedIndex;
  final ValueChanged<int> onSelected;
  final Widget? companion;

  @override
  State<FloatingScaffold> createState() => _FloatingScaffoldState();
}

class _FloatingScaffoldState extends State<FloatingScaffold> {
  bool _collapsed = false;

  void _set(bool value) {
    if (value != _collapsed) setState(() => _collapsed = value);
  }

  bool _onScroll(UserScrollNotification n) {
    if (n.metrics.axis != Axis.vertical) return false;
    // A screen reader user must be able to reach every destination at any time.
    if (n.direction == ScrollDirection.reverse && !MediaQuery.accessibleNavigationOf(context)) _set(true);
    if (n.direction == ScrollDirection.forward) _set(false);
    return false;
  }

  @override
  void didUpdateWidget(FloatingScaffold old) {
    super.didUpdateWidget(old);
    if (old.selectedIndex != widget.selectedIndex) _collapsed = false;
  }

  /// The pill gives way to the keyboard: the Scaffold would lift it above the keys, on top of what the screen shows there.
  @override
  Widget build(BuildContext context) => Scaffold(
        extendBody: true,
        drawer: widget.drawer,
        drawerEnableOpenDragGesture: false,
        body: NotificationListener<UserScrollNotification>(onNotification: _onScroll, child: widget.body),
        bottomNavigationBar: MediaQuery.viewInsetsOf(context).bottom > 0
            ? const SizedBox.shrink()
            : FloatingNavBar(
                destinations: widget.destinations,
                selectedIndex: widget.selectedIndex,
                onSelected: widget.onSelected,
                collapsed: _collapsed,
                onExpand: () => _set(false),
                companion: widget.companion,
                onDisabled: widget.onDisabled,
              ),
      );
}

/// A bottom sheet that floats clear of the screen edges over a dimmed backdrop.
Future<T?> showFloatingSheet<T>(BuildContext context, {required WidgetBuilder builder}) => showModalBottomSheet<T>(
      context: context,
      backgroundColor: Colors.transparent,
      elevation: 0,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (context) => SafeArea(
        top: false,
        minimum: const EdgeInsets.all(12),
        child: Material(
          color: Theme.of(context).colorScheme.surfaceContainerHigh,
          borderRadius: BorderRadius.circular(32),
          clipBehavior: Clip.antiAlias,
          child: SingleChildScrollView(padding: const EdgeInsets.symmetric(vertical: 12), child: builder(context)),
        ),
      ),
    );

/// Theme additions so buttons, chips, cards and snack bars match the floating bar.
ThemeData floatingTheme(ColorScheme scheme) => ThemeData(
      colorScheme: scheme,
      scaffoldBackgroundColor: scheme.surface,
      cardTheme: CardThemeData(
        color: scheme.surfaceContainer,
        elevation: 0,
        margin: EdgeInsets.zero,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(24)),
      ),
      chipTheme: const ChipThemeData(shape: StadiumBorder()),
      filledButtonTheme: const FilledButtonThemeData(style: ButtonStyle(minimumSize: WidgetStatePropertyAll(Size(48, 52)))),
      // A floating snack bar sits above the navigation bar automatically.
      snackBarTheme: SnackBarThemeData(
        behavior: SnackBarBehavior.floating,
        elevation: 0, // its shadow would be cut off at the top of the navigation bar
        shape: const StadiumBorder(),
        insetPadding: const EdgeInsets.fromLTRB(16, 0, 16, 12),
        backgroundColor: scheme.surfaceContainerHighest,
        // Built from the platform text style: a bare TextStyle here would drop the font.
        contentTextStyle: Typography.material2021().black.bodyMedium!.copyWith(color: scheme.onSurface),
        actionTextColor: scheme.primary,
      ),
    );
