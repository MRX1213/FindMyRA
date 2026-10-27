import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/auth/auth_repository.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/features/communication/data/chat_models.dart';

class ChatRepository {
  ChatRepository(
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

  Future<List<ConversationSummary>> fetchConversations() async {
    final response = await _dio.get<dynamic>('/api/v1/conversations',
        options: await _options());
    final data = response.data;
    final items = data is List<dynamic>
        ? data
        : (data as Map<String, dynamic>)['items'] as List<dynamic>? ?? const [];
    return items
        .map((item) =>
            ConversationSummary.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  Future<List<ChatMessage>> fetchMessages(String conversationId) =>
      fetchLatestMessages(conversationId);

  /// Latest window oldest-to-newest within the page (`latest=true`).
  Future<List<ChatMessage>> fetchLatestMessages(
    String conversationId, {
    int pageSize = 50,
  }) async {
    final response = await _dio.get<dynamic>(
      '/api/v1/conversations/$conversationId/messages',
      queryParameters: {'latest': true, 'pageSize': pageSize},
      options: await _options(),
    );
    return _parseMessages(response.data);
  }

  /// Older history exclusive tuple cursor (`before` + `beforeId`).
  Future<List<ChatMessage>> fetchOlderMessages(
    String conversationId,
    ChatMessage before, {
    int pageSize = 50,
  }) async {
    final response = await _dio.get<dynamic>(
      '/api/v1/conversations/$conversationId/messages',
      queryParameters: {
        'latest': true,
        'pageSize': pageSize,
        'before': before.createdAt.toUtc().toIso8601String(),
        'beforeId': before.id,
      },
      options: await _options(),
    );
    return _parseMessages(response.data);
  }

  List<ChatMessage> _parseMessages(dynamic data) {
    final items = data is List<dynamic>
        ? data
        : (data as Map<String, dynamic>)['items'] as List<dynamic>? ?? const [];
    return items
        .map((item) => ChatMessage.fromJson(item as Map<String, dynamic>))
        .toList();
  }

  Future<ChatMessage> sendMessage(String conversationId, String body) async {
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/v1/conversations/$conversationId/messages',
      data: {'body': body},
      options: await _options(),
    );
    return ChatMessage.fromJson(response.data!);
  }

  Future<ChatMessage> editMessage(
      String conversationId, String messageId, String body) async {
    final response = await _dio.put<Map<String, dynamic>>(
      '/api/v1/conversations/$conversationId/messages/$messageId',
      data: {'body': body},
      options: await _options(),
    );
    return ChatMessage.fromJson(response.data!);
  }

  Future<SectionGroupOptions> fetchSectionGroupOptions() async {
    final response = await _dio.get<Map<String, dynamic>>(
      '/api/v1/conversations/section-group-options',
      options: await _options(),
    );
    return SectionGroupOptions.fromJson(response.data!);
  }

  Future<ConversationSummary> createSectionGroup(
      String sectionId, String title) async {
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/v1/conversations/section-groups',
      data: {'sectionId': sectionId, 'title': title},
      options: await _options(),
    );
    return ConversationSummary.fromJson(response.data!);
  }

  Future<RaCollaborationOptions> fetchRaCollaborationOptions() async {
    final response = await _dio.get<Map<String, dynamic>>(
      '/api/v1/conversations/ra-collaboration-options',
      options: await _options(),
    );
    return RaCollaborationOptions.fromJson(response.data!);
  }

  Future<ConversationSummary> createBuildingRaGroup(
      String residenceHallId, String title, List<String> memberIds) async {
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/v1/conversations/building-ra-groups',
      data: {
        'residenceHallId': residenceHallId,
        'title': title,
        'memberIds': memberIds
      },
      options: await _options(),
    );
    return ConversationSummary.fromJson(response.data!);
  }

  Future<ConversationSummary> createRaDirect(String targetUserId) async {
    final response = await _dio.post<Map<String, dynamic>>(
      '/api/v1/conversations/ra-directs',
      data: {'targetUserId': targetUserId},
      options: await _options(),
    );
    return ConversationSummary.fromJson(response.data!);
  }

  Future<GroupRoster> fetchGroupRoster(String conversationId) async {
    final response = await _dio.get<Map<String, dynamic>>(
      '/api/v1/conversations/$conversationId/members',
      options: await _options(),
    );
    return GroupRoster.fromJson(response.data!);
  }

  Future<void> addGroupMember(String conversationId, String userId) async {
    await _dio.post<void>(
      '/api/v1/conversations/$conversationId/members',
      data: {'userId': userId},
      options: await _options(),
    );
  }

  Future<void> removeGroupMember(String conversationId, String userId) async {
    await _dio.delete<void>(
      '/api/v1/conversations/$conversationId/members/$userId',
      options: await _options(),
    );
  }
}
