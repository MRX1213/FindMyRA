import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/features/communication/data/chat_models.dart';
import 'package:findmyra_mobile/features/communication/data/chat_repository.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

final chatRepositoryProvider = Provider<ChatRepository>((ref) {
  return ChatRepository(
    config: ref.watch(appConfigProvider),
    authRepository: ref.watch(authRepositoryProvider),
  );
});

final conversationsProvider =
    FutureProvider.autoDispose<List<ConversationSummary>>((ref) {
  return ref.watch(chatRepositoryProvider).fetchConversations();
});

final messagesProvider =
    FutureProvider.autoDispose.family<List<ChatMessage>, String>((ref, id) {
  return ref.watch(chatRepositoryProvider).fetchMessages(id);
});

final sectionGroupOptionsProvider =
    FutureProvider.autoDispose<SectionGroupOptions>((ref) {
  return ref.watch(chatRepositoryProvider).fetchSectionGroupOptions();
});

final raCollaborationOptionsProvider =
    FutureProvider.autoDispose<RaCollaborationOptions>((ref) {
  return ref.watch(chatRepositoryProvider).fetchRaCollaborationOptions();
});

final groupRosterProvider =
    FutureProvider.autoDispose.family<GroupRoster, String>((ref, id) {
  return ref.watch(chatRepositoryProvider).fetchGroupRoster(id);
});
