/// What the Control screen keeps between visits.
library;

import 'haptics.dart';
import 'pad.dart';

/// Everything the Control screen keeps between visits. Saved on the phone only.
class ControlPrefs {
  const ControlPrefs({
    this.speed = 1.5,
    this.acceleration = Acceleration.medium,
    this.tapToClick = true,
    this.naturalScroll = true,
    this.scrollSpeed = 1.0,
    this.palmRejection = true,
    this.edgeGuard = true,
    this.haptics = const HapticSettings(),
    this.windowStrip = true,
    this.windowSensitivity = 1.0,
  });

  final double speed;
  final Acceleration acceleration;
  final bool tapToClick, naturalScroll, palmRejection, edgeGuard;

  /// How far a page scrolls for the same finger movement (0.5 slower to 3 faster); it applies to two fingers and to the scroll bar.
  final double scrollSpeed;
  final HapticSettings haptics;

  /// The strip beside the scroll strip that switches windows, and how fast it steps (0.5 slower to 2 faster).
  final bool windowStrip;
  final double windowSensitivity;

  /// Finger travel for one step along the Windows strip, in logical pixels: 24 (quick) to 96 (slow).
  double get windowStep => 48 / windowSensitivity;

  ControlPrefs copyWith({
    double? speed,
    Acceleration? acceleration,
    bool? tapToClick,
    bool? naturalScroll,
    double? scrollSpeed,
    bool? palmRejection,
    bool? edgeGuard,
    HapticSettings? haptics,
    bool? windowStrip,
    double? windowSensitivity,
  }) =>
      ControlPrefs(
        speed: speed ?? this.speed,
        acceleration: acceleration ?? this.acceleration,
        tapToClick: tapToClick ?? this.tapToClick,
        naturalScroll: naturalScroll ?? this.naturalScroll,
        scrollSpeed: scrollSpeed ?? this.scrollSpeed,
        palmRejection: palmRejection ?? this.palmRejection,
        edgeGuard: edgeGuard ?? this.edgeGuard,
        haptics: haptics ?? this.haptics,
        windowStrip: windowStrip ?? this.windowStrip,
        windowSensitivity: windowSensitivity ?? this.windowSensitivity,
      );

  PadSettings get pad => PadSettings(speed: speed, tapToClick: tapToClick, naturalScroll: naturalScroll, acceleration: acceleration, scrollSpeed: scrollSpeed);

  Map<String, dynamic> toJson() => {
        'speed': speed,
        'acceleration': acceleration.name,
        'tapToClick': tapToClick,
        'naturalScroll': naturalScroll,
        'scrollSpeed': scrollSpeed,
        'palmRejection': palmRejection,
        'edgeGuard': edgeGuard,
        'haptics': haptics.toJson(),
        'windowStrip': windowStrip,
        'windowSensitivity': windowSensitivity,
      };

  /// Anything missing or damaged falls back to its default, so an old or edited file never stops the screen opening.
  static ControlPrefs fromJson(Object? json) {
    if (json is! Map<String, dynamic>) return const ControlPrefs();
    final speed = json['speed'];
    return ControlPrefs(
      speed: speed is num ? speed.toDouble().clamp(0.5, 3.0) : 1.5,
      acceleration: Acceleration.values.asNameMap()[json['acceleration']] ?? Acceleration.medium,
      tapToClick: json['tapToClick'] != false,
      naturalScroll: json['naturalScroll'] != false,
      scrollSpeed: json['scrollSpeed'] is num ? (json['scrollSpeed'] as num).toDouble().clamp(0.5, 3.0) : 1.0,
      palmRejection: json['palmRejection'] != false,
      edgeGuard: json['edgeGuard'] != false,
      haptics: HapticSettings.fromJson(json['haptics']),
      windowStrip: json['windowStrip'] != false,
      windowSensitivity: json['windowSensitivity'] is num ? (json['windowSensitivity'] as num).toDouble().clamp(0.5, 2.0) : 1.0,
    );
  }
}
