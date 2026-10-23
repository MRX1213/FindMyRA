import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/auth/auth_repository.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/core/network/api_failure.dart';
import 'package:findmyra_mobile/features/housing_confirmation/data/housing_confirmation_models.dart';

class HousingConfirmationRepository {
  HousingConfirmationRepository({
    required AppConfig config,
    required AuthRepository authRepository,
    Dio? dio,
  })  : _authRepository = authRepository,
        _dio = dio ?? Dio(BaseOptions(baseUrl: config.apiBaseUrl));

  final AuthRepository _authRepository;
  final Dio _dio;

  Future<Options> _options() async {
    final token = await _authRepository.readAccessToken();
    if (token == null) throw StateError('Authentication is required.');
    return Options(headers: {'Authorization': 'Bearer $token'});
  }

  Future<List<PendingHousingConfirmation>> fetchPending() async {
    try {
      final response = await _dio.get<Map<String, dynamic>>(
        '/api/v1/housing-confirmations/pending',
        options: await _options(),
      );
      return (response.data?['items'] as List<dynamic>? ?? const [])
          .map((item) =>
              PendingHousingConfirmation.fromJson(item as Map<String, dynamic>))
          .toList();
    } on DioException catch (error) {
      throw apiFailureFrom(
          error, 'Could not load pending confirmations. Please try again.');
    }
  }

  Future<void> confirm({
    required String userId,
    required String expectedUpdatedAt,
    String? sectionId,
  }) async {
    try {
      await _dio.post<dynamic>(
        '/api/v1/housing-confirmations/$userId/confirm',
        data: {
          if (sectionId != null) 'sectionId': sectionId,
          'expectedUpdatedAt': expectedUpdatedAt,
        },
        options: await _options(),
      );
    } on DioException catch (error) {
      throw apiFailureFrom(
          error, 'Could not confirm this housing. Please try again.');
    }
  }

  Future<void> reject({
    required String userId,
    required String expectedUpdatedAt,
  }) async {
    try {
      await _dio.post<dynamic>(
        '/api/v1/housing-confirmations/$userId/reject',
        data: {'expectedUpdatedAt': expectedUpdatedAt},
        options: await _options(),
      );
    } on DioException catch (error) {
      throw apiFailureFrom(
          error, 'Could not reject this housing. Please try again.');
    }
  }
}
