import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/auth/auth_repository.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/features/requests/data/task_models.dart';

class TaskRepository {
  TaskRepository({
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

  Future<List<RdTaskSummary>> fetchAssignedTasks() async {
    final response = await _dio.get<List<dynamic>>(
      '/api/v1/tasks',
      options: await _options(),
    );
    return (response.data ?? const [])
        .map((item) => RdTaskSummary.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  Future<RdTaskSummary> complete(String taskId) async {
    final response = await _dio.put<Map<String, dynamic>>(
      '/api/v1/tasks/$taskId/completion',
      options: await _options(),
    );
    return RdTaskSummary.fromJson(response.data!);
  }
}
