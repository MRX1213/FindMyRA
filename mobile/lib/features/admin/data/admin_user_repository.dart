import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/auth/auth_repository.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/core/network/api_failure.dart';
import 'package:findmyra_mobile/features/admin/data/admin_user_models.dart';

class AdminUserRepository {
  AdminUserRepository({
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

  Future<AdminUserPage> fetchUsers({
    String search = '',
    int page = 1,
    int pageSize = 20,
  }) async {
    try {
      final response = await _dio.get<Map<String, dynamic>>(
        '/api/v1/admin/users',
        queryParameters: {
          'search': search.trim(),
          'page': page,
          'pageSize': pageSize,
        },
        options: await _options(),
      );
      return AdminUserPage.fromJson(response.data!);
    } on DioException catch (error) {
      throw apiFailureFrom(error, 'Could not load users. Please try again.');
    }
  }

  Future<AdminUserSummary> createUser({
    required String email,
    required String displayName,
    required String role,
    String? sectionId,
    String? residenceHallId,
    String? firstName,
    String? lastName,
  }) async {
    try {
      final response = await _dio.post<Map<String, dynamic>>(
        '/api/v1/admin/users',
        data: {
          'email': email.trim(),
          'displayName': displayName.trim(),
          'role': role,
          if (sectionId != null) 'sectionId': sectionId,
          if (residenceHallId != null) 'residenceHallId': residenceHallId,
          if (firstName != null && firstName.trim().isNotEmpty)
            'firstName': firstName.trim(),
          if (lastName != null && lastName.trim().isNotEmpty)
            'lastName': lastName.trim(),
        },
        options: await _options(),
      );
      return AdminUserSummary.fromJson(response.data!);
    } on DioException catch (error) {
      throw apiFailureFrom(
          error, 'Could not create the user. Please try again.');
    }
  }

  Future<AdminUserSummary> updateUser(
    String id, {
    String? displayName,
    String? role,
    bool? isActive,
    String? sectionId,
    String? residenceHallId,
    required bool confirmSensitiveChange,
  }) async {
    try {
      final response = await _dio.put<Map<String, dynamic>>(
        '/api/v1/admin/users/$id',
        data: {
          if (displayName != null) 'displayName': displayName.trim(),
          if (role != null) 'role': role,
          if (isActive != null) 'isActive': isActive,
          if (sectionId != null) 'sectionId': sectionId,
          if (residenceHallId != null) 'residenceHallId': residenceHallId,
          'confirmSensitiveChange': confirmSensitiveChange,
        },
        options: await _options(),
      );
      return AdminUserSummary.fromJson(response.data!);
    } on DioException catch (error) {
      throw apiFailureFrom(
          error, 'Could not update the user. Please try again.');
    }
  }
}
