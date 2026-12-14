import 'package:flutter/material.dart';

import 'floating/floating.dart';

/// Tokens from docs/design/design-system.md, mapped onto a Material colour scheme.
ThemeData appTheme(Brightness brightness) {
  final dark = brightness == Brightness.dark;
  Color pick(int night, int day) => Color(dark ? night : day);
  final text = pick(0xFFE8E9F2, 0xFF1B1D2A);
  return floatingTheme(ColorScheme.fromSeed(seedColor: const Color(0xFF4F46E5), brightness: brightness).copyWith(
    primary: pick(0xFFA5B4FC, 0xFF4338CA),
    onPrimary: pick(0xFF101117, 0xFFFFFFFF),
    secondaryContainer: pick(0xFF2B2C57, 0xFFE7E7FD),
    onSecondaryContainer: text,
    surface: pick(0xFF101117, 0xFFF5F6FA),
    surfaceContainer: pick(0xFF1A1C25, 0xFFFFFFFF),
    surfaceContainerHigh: pick(0xFF242736, 0xFFFFFFFF),
    surfaceContainerHighest: pick(0xFF2E3244, 0xFFEDEEF6),
    onSurface: text,
    onSurfaceVariant: pick(0xFFA5A9BD, 0xFF565B6E),
    outlineVariant: pick(0xFF333749, 0xFFDDDFEA),
    error: pick(0xFFFCA5A5, 0xFFB91C1C),
  ));
}
