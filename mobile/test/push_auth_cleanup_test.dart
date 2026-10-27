import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/auth/auth_repository.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();
  test('logout invokes push cleanup while old credentials are available',
      () async {
    FlutterSecureStorage.setMockInitialValues(
        {'access_token': 'old-private-session'});
    const storage = FlutterSecureStorage();
    String? cleanupToken;
    final repository = AuthRepository(
      config: AppConfig(
          apiBaseUrl: 'https://example.invalid', enableDevLogin: false),
      dio: Dio(),
      secureStorage: storage,
      beforeSessionChange: () async {
        cleanupToken = await storage.read(key: 'access_token');
      },
    );
    await repository.logout();
    expect(cleanupToken, 'old-private-session');
    expect(await storage.read(key: 'access_token'), isNull);
  });

  test('account switch cleans up with old credentials before replacing tokens',
      () async {
    FlutterSecureStorage.setMockInitialValues(
        {'access_token': 'old-private-session'});
    const storage = FlutterSecureStorage();
    String? cleanupToken;
    final dio = Dio()
      ..interceptors.add(InterceptorsWrapper(onRequest: (options, handler) {
        handler.resolve(Response(requestOptions: options, data: {
          'accessToken': 'new-private-session',
          'refreshToken': 'new-private-refresh',
          'accessTokenExpiresAt': '2030-01-01T00:00:00Z',
          'userId': 'synthetic-user',
          'role': 'Student',
          'displayName': 'Synthetic',
        }));
      }));
    final repository = AuthRepository(
      config: AppConfig(
          apiBaseUrl: 'https://example.invalid', enableDevLogin: true),
      dio: dio,
      secureStorage: storage,
      beforeSessionChange: () async {
        cleanupToken = await storage.read(key: 'access_token');
      },
    );
    await repository.loginWithDevUser('synthetic-user');
    expect(cleanupToken, 'old-private-session');
    expect(await storage.read(key: 'access_token'), 'new-private-session');
  });
}
