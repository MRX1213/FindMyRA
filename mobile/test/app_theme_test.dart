import 'package:findmyra_mobile/core/theme/app_theme.dart';
import 'package:findmyra_mobile/core/theme/app_theme_mode.dart';
import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/features/requests/presentation/request_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('AppThemeMode labels are defined', () {
    expect(AppThemeMode.system.label, 'System');
    expect(AppThemeMode.light.label, 'Light');
    expect(AppThemeMode.dark.label, 'Dark');
  });

  test('light theme uses the Pitt demonstration palette', () {
    final theme = AppTheme.light();

    expect(theme.colorScheme.primary, const Color(0xFF003594));
    expect(theme.colorScheme.secondary, const Color(0xFFFFB81C));
    expect(theme.scaffoldBackgroundColor, const Color(0xFFF7F8FC));
    expect(theme.appBarTheme.backgroundColor, const Color(0xFF001F5B));
    expect(theme.appBarTheme.foregroundColor, Colors.white);
    final shape = theme.cardTheme.shape! as RoundedRectangleBorder;
    final radius = shape.borderRadius.resolve(TextDirection.ltr).topLeft.x;
    expect(radius, 20);
  });

  test('demonstration appearance defaults to the Pitt light theme', () {
    final container = ProviderContainer();
    addTearDown(container.dispose);

    expect(container.read(themeModeProvider), AppThemeMode.light);
  });

  test('dark theme gives the selected navigation label a high-contrast color',
      () {
    final selectedLabelStyle = AppTheme.dark()
        .navigationBarTheme
        .labelTextStyle!
        .resolve({WidgetState.selected});

    expect(selectedLabelStyle?.color, PittColors.gold);
  });

  testWidgets(
      'student dashboard does not force a white tab surface in dark mode',
      (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        theme: AppTheme.light(),
        darkTheme: AppTheme.dark(),
        themeMode: ThemeMode.dark,
        home: const Scaffold(
          body: StudentRequestsDashboard(
            supplyContent: SizedBox(),
            vacuumContent: SizedBox(),
            activityContent: SizedBox(),
          ),
        ),
      ),
    );

    final whiteMaterials = tester
        .widgetList<Material>(find.byType(Material))
        .where((material) => material.color == Colors.white);

    expect(whiteMaterials, isEmpty);
  });
}
