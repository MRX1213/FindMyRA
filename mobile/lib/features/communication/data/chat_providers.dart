import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/realtime/chat_realtime_providers.dart';
import 'package:findmyra_mobile/features/communication/data/chat_models.dart';
import 'package:findmyra_mobile/features/communication/data/chat_repository.dart';
import 'package:findmyra_mobile/features/communication/data/live_chat_controller.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

final chatRepositoryProvider = Provider<ChatRepository>((ref) {
  return ChatRepository(
    config: ref.watch(appConfigProvider),
    authRepository: ref.watch(authRepositoryProvider),
  );
});

/// Keeps one authenticated SignalR connection alive and refreshes the list on hints.
final Provider<ChatRealtimeSession> chatRealtimeBootstrapProvider =
    Provider<ChatRealtimeSession>((ref) {
  final session = ref.watch(chatRealtimeProvider);
  final sub = session.changes.listen((_) {
    ref.invalidate(conversationsProvider);
  });
  ref.onDispose(sub.cancel);
  return session;
});

final AutoDisposeFutureProvider<List<ConversationSummary>> conversationsProvider =
    FutureProvider.autoDispose<List<ConversationSummary>>((ref) {
  ref.watch(chatRealtimeBootstrapProvider);
  return ref.watch(chatRepositoryProvider).fetchConversations();
});

final liveMessagesProvider = StateNotifierProvider.autoDispose
    .family<LiveMessagesController, AsyncValue<List<ChatMessage>>, String>(
        (ref, id) {
  final repo = ref.watch(chatRepositoryProvider);
  final session = ref.watch(chatRealtimeProvider);
  return LiveMessagesController(
    id,
    session.changes,
    ({ChatMessage? before}) => before == null
        ? repo.fetchLatestMessages(id)
        : repo.fetchOlderMessages(id, before),
  );
});

final AutoDisposeStreamProvider<bool> chatConnectionProvider =
    StreamProvider.autoDispose<bool>((ref) {
  final session = ref.watch(chatRealtimeProvider);
  return session.connectionStates.startWith(session.isConnected);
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

extension on Stream<bool> {
  Stream<bool> startWith(bool value) async* {
    yield value;
    yield* this;
  }
}
