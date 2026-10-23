import 'package:flutter/foundation.dart';

class AppConfig {
  AppConfig({
    required this.apiBaseUrl,
    this.enableDevLogin = false,
  });

  final String apiBaseUrl;

  /// Optional Development demo-account picker. Defaults off so production and
  /// public-test builds never fetch `/auth/dev/users` or show role editors.
  final bool enableDevLogin;

  static AppConfig fromEnvironment() {
    final defaultBaseUrl = defaultTargetPlatform == TargetPlatform.iOS
        ? 'http://localhost:8080'
        : 'http://10.0.2.2:8080';
    const baseUrl = String.fromEnvironment(
      'API_BASE_URL',
      defaultValue: 'http://10.0.2.2:8080',
    );
    const enableDevLogin = bool.fromEnvironment(
      'ENABLE_DEV_LOGIN',
      defaultValue: false,
    );
    return AppConfig(
      apiBaseUrl: const String.fromEnvironment('API_BASE_URL').isEmpty
          ? defaultBaseUrl
          : baseUrl,
      enableDevLogin: enableDevLogin,
    );
  }
}
