import 'package:findmyra_mobile/core/theme/app_theme_mode.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('AppThemeMode labels are defined', () {
    expect(AppThemeMode.system.label, 'System');
    expect(AppThemeMode.light.label, 'Light');
    expect(AppThemeMode.dark.label, 'Dark');
  });
}
