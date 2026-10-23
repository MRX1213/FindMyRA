import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/push/push_models.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class PushTokenApi {
  PushTokenApi({
    required Dio dio,
    FlutterSecureStorage? secureStorage,
  })  : _dio = dio,
        _secureStorage = secureStorage ?? const FlutterSecureStorage();

  static const _accessTokenKey = 'access_token';
  static const _deviceIdKey = 'push_device_id';

  final Dio _dio;
  final FlutterSecureStorage _secureStorage;

  Future<String> deviceId() async {
    final existing = await _secureStorage.read(key: _deviceIdKey);
    if (existing != null && existing.isNotEmpty) {
      return existing;
    }
    final created =
        'dev-${DateTime.now().toUtc().millisecondsSinceEpoch}-${_randomSuffix()}';
    await _secureStorage.write(key: _deviceIdKey, value: created);
    return created;
  }

  Future<PushRegistrationResult> register({
    required String platform,
    required String token,
  }) async {
    final accessToken = await _secureStorage.read(key: _accessTokenKey);
    if (accessToken == null) {
      throw StateError('Cannot register push token without an access token.');
    }

    final id = await deviceId();
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/v1/devices/push-tokens',
      data: {
        'platform': platform,
        'token': token,
        'deviceId': id,
      },
      options: Options(headers: {'Authorization': 'Bearer $accessToken'}),
    );
    return PushRegistrationResult.fromJson(response.data ?? const {});
  }

  Future<void> unlinkCurrentDevice() async {
    final accessToken = await _secureStorage.read(key: _accessTokenKey);
    if (accessToken == null) {
      return;
    }

    final id = await _secureStorage.read(key: _deviceIdKey);
    if (id == null || id.isEmpty) {
      return;
    }

    try {
      await _dio.delete<void>(
        '/api/v1/devices/push-tokens',
        queryParameters: {'deviceId': id},
        options: Options(headers: {'Authorization': 'Bearer $accessToken'}),
      );
    } on DioException {
      // Best-effort unlink on logout / account switch.
    }
  }

  static String _randomSuffix() =>
      DateTime.now().microsecondsSinceEpoch.toRadixString(36);
}
