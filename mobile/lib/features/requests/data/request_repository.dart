import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/auth/auth_repository.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/features/requests/data/request_models.dart';

String? supplyRequestApiMessage(Object? responseData) {
  if (responseData is Map && responseData['message'] is String) {
    final message = (responseData['message'] as String).trim();
    return message.isEmpty ? null : message;
  }
  return null;
}

class SupplyRequestSubmissionException implements Exception {
  const SupplyRequestSubmissionException(this.message);

  final String message;

  @override
  String toString() => message;
}

class RequestRepository {
  RequestRepository(
      {required AppConfig config,
      required AuthRepository authRepository,
      Dio? dio})
      : _authRepository = authRepository,
        _dio = dio ?? Dio(BaseOptions(baseUrl: config.apiBaseUrl));

  final AuthRepository _authRepository;
  final Dio _dio;

  Future<Options> _options() async {
    final token = await _authRepository.readAccessToken();
    if (token == null) throw StateError('Authentication is required.');
    return Options(headers: {'Authorization': 'Bearer $token'});
  }

  Future<List<SupplyItem>> fetchCatalog() async {
    final response = await _dio.get<List<dynamic>>('/api/v1/supply-items',
        options: await _options());
    return (response.data ?? const [])
        .map((item) => SupplyItem.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  Future<List<SupplyRequestSummary>> fetchRequests() async {
    final response = await _dio.get<Map<String, dynamic>>(
        '/api/v1/supply-requests',
        options: await _options());
    final items = response.data?['items'] as List<dynamic>? ?? const [];
    return items
        .map((item) =>
            SupplyRequestSummary.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  Future<SupplyRequestSummary> submitSupplyRequest(
      SupplyRequestDraft draft) async {
    try {
      final response = await _dio.post<Map<String, dynamic>>(
        '/api/v1/supply-requests',
        data: draft.toJson(),
        options: await _options(),
      );
      return SupplyRequestSummary.fromJson(response.data!);
    } on DioException catch (error) {
      throw SupplyRequestSubmissionException(
        supplyRequestApiMessage(error.response?.data) ??
            'Could not submit the request. Please try again.',
      );
    }
  }

  Future<SupplyRequestSummary> fulfillSupplyRequest(String requestId) async {
    final response = await _dio.put<Map<String, dynamic>>(
      '/api/v1/supply-requests/$requestId/fulfillment',
      options: await _options(),
    );
    return SupplyRequestSummary.fromJson(response.data!);
  }
}
