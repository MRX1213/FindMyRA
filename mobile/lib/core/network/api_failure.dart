import 'package:dio/dio.dart';

class ApiFailure implements Exception {
  const ApiFailure(this.message, {this.statusCode});

  final String message;
  final int? statusCode;

  bool get isConflict => statusCode == 409;

  @override
  String toString() => message;
}

ApiFailure apiFailureFrom(DioException error, String fallback) {
  final data = error.response?.data;
  String? message;
  if (data is Map) {
    final candidate = data['message'] ?? data['detail'] ?? data['title'];
    if (candidate is String && candidate.isNotEmpty) message = candidate;
  }
  return ApiFailure(message ?? fallback,
      statusCode: error.response?.statusCode);
}
