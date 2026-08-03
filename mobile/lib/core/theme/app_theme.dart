import 'package:flutter/material.dart';
import 'package:findmyra_mobile/core/theme/app_theme_mode.dart';
import 'package:findmyra_mobile/core/theme/pitt_colors.dart';

class AppTheme {
  static ThemeData light() {
    final colorScheme = ColorScheme.fromSeed(
      seedColor: PittColors.navy,
      brightness: Brightness.light,
    ).copyWith(
      primary: PittColors.navy,
      onPrimary: Colors.white,
      primaryContainer: PittColors.paleBlue,
      onPrimaryContainer: PittColors.deepNavy,
      secondary: PittColors.gold,
      onSecondary: PittColors.deepNavy,
      secondaryContainer: PittColors.paleGold,
      onSecondaryContainer: PittColors.deepNavy,
      surface: Colors.white,
      onSurface: PittColors.ink,
      outline: PittColors.border,
      error: PittColors.danger,
    );

    return _buildTheme(
      colorScheme: colorScheme,
      scaffoldBackgroundColor: PittColors.canvas,
      appBarBackgroundColor: PittColors.deepNavy,
      cardColor: Colors.white,
    );
  }

  static ThemeData dark() {
    final colorScheme = ColorScheme.fromSeed(
      seedColor: PittColors.sky,
      brightness: Brightness.dark,
    ).copyWith(
      primary: PittColors.sky,
      onPrimary: PittColors.darkCanvas,
      primaryContainer: PittColors.navy,
      onPrimaryContainer: Colors.white,
      secondary: PittColors.gold,
      onSecondary: PittColors.deepNavy,
      secondaryContainer: const Color(0xFF5B4300),
      onSecondaryContainer: PittColors.paleGold,
      surface: PittColors.darkSurface,
      onSurface: Colors.white,
      outline: const Color(0xFF566887),
    );

    return _buildTheme(
      colorScheme: colorScheme,
      scaffoldBackgroundColor: PittColors.darkCanvas,
      appBarBackgroundColor: PittColors.deepNavy,
      cardColor: PittColors.darkSurface,
    );
  }

  static ThemeData _buildTheme({
    required ColorScheme colorScheme,
    required Color scaffoldBackgroundColor,
    required Color appBarBackgroundColor,
    required Color cardColor,
  }) {
    final base = ThemeData(
      useMaterial3: true,
      colorScheme: colorScheme,
      scaffoldBackgroundColor: scaffoldBackgroundColor,
    );
    final selectedNavigationLabelColor =
        colorScheme.brightness == Brightness.dark
            ? PittColors.gold
            : PittColors.deepNavy;
    final textTheme = base.textTheme.copyWith(
      headlineLarge: base.textTheme.headlineLarge?.copyWith(
        fontWeight: FontWeight.w800,
        letterSpacing: -0.8,
      ),
      headlineMedium: base.textTheme.headlineMedium?.copyWith(
        fontWeight: FontWeight.w800,
        letterSpacing: -0.5,
      ),
      headlineSmall: base.textTheme.headlineSmall?.copyWith(
        fontWeight: FontWeight.w800,
      ),
      titleLarge: base.textTheme.titleLarge?.copyWith(
        fontWeight: FontWeight.w700,
      ),
      titleMedium: base.textTheme.titleMedium?.copyWith(
        fontWeight: FontWeight.w700,
      ),
      labelLarge: base.textTheme.labelLarge?.copyWith(
        fontWeight: FontWeight.w700,
        letterSpacing: 0.1,
      ),
    );

    return base.copyWith(
      textTheme: textTheme,
      appBarTheme: AppBarTheme(
        backgroundColor: appBarBackgroundColor,
        foregroundColor: Colors.white,
        surfaceTintColor: Colors.transparent,
        elevation: 0,
        scrolledUnderElevation: 0,
        titleTextStyle: textTheme.titleLarge?.copyWith(color: Colors.white),
        iconTheme: const IconThemeData(color: Colors.white),
      ),
      cardTheme: CardThemeData(
        color: cardColor,
        surfaceTintColor: Colors.transparent,
        margin: EdgeInsets.zero,
        elevation: 1.5,
        shadowColor: PittColors.deepNavy.withValues(alpha: 0.10),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(20)),
      ),
      navigationBarTheme: NavigationBarThemeData(
        backgroundColor: cardColor,
        surfaceTintColor: Colors.transparent,
        elevation: 10,
        height: 72,
        indicatorColor: PittColors.paleGold,
        iconTheme: WidgetStateProperty.resolveWith(
          (states) => IconThemeData(
            color: states.contains(WidgetState.selected)
                ? PittColors.deepNavy
                : colorScheme.onSurface.withValues(alpha: 0.62),
          ),
        ),
        labelTextStyle: WidgetStateProperty.resolveWith(
          (states) => textTheme.labelSmall?.copyWith(
            color: states.contains(WidgetState.selected)
                ? selectedNavigationLabelColor
                : colorScheme.onSurface.withValues(alpha: 0.68),
            fontWeight: states.contains(WidgetState.selected)
                ? FontWeight.w800
                : FontWeight.w600,
          ),
        ),
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          backgroundColor: PittColors.gold,
          foregroundColor: PittColors.deepNavy,
          disabledBackgroundColor: PittColors.border,
          disabledForegroundColor: PittColors.mutedInk,
          minimumSize: const Size(0, 52),
          padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 14),
          shape:
              RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
          textStyle: textTheme.labelLarge,
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          foregroundColor: colorScheme.primary,
          minimumSize: const Size(0, 50),
          side: BorderSide(color: colorScheme.outline),
          shape:
              RoundedRectangleBorder(borderRadius: BorderRadius.circular(14)),
          textStyle: textTheme.labelLarge,
        ),
      ),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: cardColor,
        contentPadding:
            const EdgeInsets.symmetric(horizontal: 16, vertical: 15),
        border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide(color: colorScheme.outline),
        ),
        enabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide(color: colorScheme.outline),
        ),
        focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(14),
          borderSide: BorderSide(color: colorScheme.primary, width: 2),
        ),
      ),
      tabBarTheme: TabBarThemeData(
        labelColor: colorScheme.primary,
        unselectedLabelColor: colorScheme.onSurface.withValues(alpha: 0.58),
        indicatorColor: PittColors.gold,
        indicatorSize: TabBarIndicatorSize.tab,
        dividerColor: Colors.transparent,
        labelStyle: textTheme.labelLarge,
      ),
      chipTheme: base.chipTheme.copyWith(
        backgroundColor: colorScheme.primaryContainer,
        side: BorderSide.none,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
        labelStyle: textTheme.labelMedium,
      ),
      snackBarTheme: const SnackBarThemeData(
        backgroundColor: PittColors.deepNavy,
        contentTextStyle: TextStyle(color: Colors.white),
        behavior: SnackBarBehavior.floating,
      ),
      dividerTheme: DividerThemeData(
        color: colorScheme.outline.withValues(alpha: 0.7),
        thickness: 1,
      ),
    );
  }

  static ThemeMode toFlutterThemeMode(AppThemeMode mode) => switch (mode) {
        AppThemeMode.system => ThemeMode.system,
        AppThemeMode.light => ThemeMode.light,
        AppThemeMode.dark => ThemeMode.dark,
      };
}
