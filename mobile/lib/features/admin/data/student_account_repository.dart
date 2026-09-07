import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/auth/auth_repository.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/features/admin/data/student_account_models.dart';

class StudentAccountProvisioningException implements Exception {
  const StudentAccountProvisioningException(this.message);

  final String message;

  @override
  String toString() => message;
}

class StudentAccountRepository {
  StudentAccountRepository({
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

  Future<List<StudentPlacementOption>> fetchPlacementOptions() async {
    final response = await _dio.get<List<dynamic>>(
      '/api/v1/admin/student-accounts/placement-options',
      options: await _options(),
    );
    return (response.data ?? const [])
        .map((item) =>
            StudentPlacementOption.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  Future<ProvisionedStudentAccount> provision({
    required String displayName,
    required String email,
    required String sectionId,
  }) async {
    try {
      final response = await _dio.post<Map<String, dynamic>>(
        '/api/v1/admin/student-accounts',
        data: {
          'displayName': displayName.trim(),
          'email': email.trim(),
          'sectionId': sectionId,
        },
        options: await _options(),
      );
      return ProvisionedStudentAccount.fromJson(response.data!);
    } on DioException catch (error) {
      final data = error.response?.data;
      final message = data is Map && data['message'] is String
          ? data['message'] as String
          : 'Could not create the student account. Please try again.';
      throw StudentAccountProvisioningException(message);
    }
  }
}
