import 'package:flutter/foundation.dart';

class AppConfig {
  AppConfig({required this.apiBaseUrl});

  final String apiBaseUrl;

  static AppConfig fromEnvironment() {
    final defaultBaseUrl = defaultTargetPlatform == TargetPlatform.iOS
        ? 'http://localhost:8080'
        : 'http://10.0.2.2:8080';
    const baseUrl = String.fromEnvironment(
      'API_BASE_URL',
      defaultValue: 'http://10.0.2.2:8080',
    );
    return AppConfig(
      apiBaseUrl: const String.fromEnvironment('API_BASE_URL').isEmpty
          ? defaultBaseUrl
          : baseUrl,
    );
  }
}
