import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class AuthRepository {
  AuthRepository({
    required AppConfig config,
    FlutterSecureStorage? secureStorage,
    Dio? dio,
  })  : _secureStorage = secureStorage ?? const FlutterSecureStorage(),
        _dio = dio ??
            Dio(
              BaseOptions(
                baseUrl: config.apiBaseUrl,
                connectTimeout: const Duration(seconds: 10),
                receiveTimeout: const Duration(seconds: 15),
                headers: {'Accept': 'application/json'},
              ),
            );

  static const _accessTokenKey = 'access_token';
  static const _refreshTokenKey = 'refresh_token';

  final FlutterSecureStorage _secureStorage;
  final Dio _dio;

  Future<List<DevUser>> fetchDevUsers() async {
    final response = await _dio.get<List<dynamic>>('/api/v1/auth/dev/users');
    final data = response.data ?? [];
    return data
        .map((item) => DevUser.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  Future<AuthTokens> loginWithDevUser(String userId) async {
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/v1/auth/dev/login',
      data: {'userId': userId},
    );

    final tokens = AuthTokens.fromJson(response.data!);
    await _secureStorage.write(key: _accessTokenKey, value: tokens.accessToken);
    await _secureStorage.write(
        key: _refreshTokenKey, value: tokens.refreshToken);
    return tokens;
  }

  Future<EmailCodeChallenge> requestEmailCode(String email) async {
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/v1/auth/email-code/request',
      data: {'email': email},
    );
    return EmailCodeChallenge.fromJson(response.data!);
  }

  Future<AuthTokens> verifyEmailCode(
      String challengeId, String email, String code) async {
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/v1/auth/email-code/verify',
      data: {'challengeId': challengeId, 'email': email, 'code': code},
    );
    final tokens = AuthTokens.fromJson(response.data!);
    await _secureStorage.write(key: _accessTokenKey, value: tokens.accessToken);
    await _secureStorage.write(
        key: _refreshTokenKey, value: tokens.refreshToken);
    return tokens;
  }

  Future<DevUser> updateDevUserRole(String userId, String role) async {
    final response = await _dio.put<Map<String, dynamic>>(
      '/api/v1/auth/dev/users/$userId/role',
      data: {'role': role},
    );
    return DevUser.fromJson(response.data!);
  }

  Future<CurrentUser> fetchCurrentUser() async {
    final accessToken = await _secureStorage.read(key: _accessTokenKey);
    if (accessToken == null) {
      throw StateError('No access token stored.');
    }

    final response = await _dio.get<Map<String, dynamic>>(
      '/api/v1/users/me',
      options: Options(headers: {'Authorization': 'Bearer $accessToken'}),
    );

    return CurrentUser.fromJson(response.data!);
  }

  Future<void> logout() async {
    await _secureStorage.delete(key: _accessTokenKey);
    await _secureStorage.delete(key: _refreshTokenKey);
  }

  Future<String?> readAccessToken() =>
      _secureStorage.read(key: _accessTokenKey);
}
