import 'dart:async';
import 'package:flutter/widgets.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'chat_realtime_service.dart';
import 'signalr_chat_gateway.dart';

final chatRealtimeGatewayProvider = Provider<ChatRealtimeGateway>((ref) =>
    SignalRChatGateway(ref.watch(appConfigProvider).apiBaseUrl));

/// Owned at app scope, not the IndexedStack's mounted status.
/// A single lifecycle observer stops transport in all non-resumed states.
final chatRealtimeProvider = Provider<ChatRealtimeSession>((ref) {
  final session = ChatRealtimeSession(
    ChatRealtimeService(ref.watch(chatRealtimeGatewayProvider)),
    () async => ref.read(authControllerProvider).isAuthenticated
        ? ref.read(authRepositoryProvider).readAccessToken()
        : null,
  );
  ref.listen(authControllerProvider, (_, __) => session.sync());
  ref.onDispose(() => unawaited(session.dispose()));
  unawaited(session.sync());
  return session;
});

class ChatRealtimeSession with WidgetsBindingObserver {
  ChatRealtimeSession(this.service, this.readToken) {
    WidgetsBinding.instance.addObserver(this);
  }
  final ChatRealtimeService service;
  final Future<String?> Function() readToken;
  bool _disposed = false;
  int _generation = 0;
  bool get foreground =>
      WidgetsBinding.instance.lifecycleState == null ||
      WidgetsBinding.instance.lifecycleState == AppLifecycleState.resumed;
  Stream<ChatChange> get changes => service.changes;
  Stream<bool> get connectionStates => service.connectionStates;
  bool get isConnected => service.isConnected;

  Future<void> sync() async {
    final generation = ++_generation;
    if (_disposed) return;
    if (!foreground) {
      await service.updateSession(token: null, foreground: false);
      return;
    }
    final token = await readToken();
    if (!_disposed && generation == _generation) {
      await service.updateSession(token: token, foreground: foreground);
    }
  }

  /// Call after any credential rotation, before using the new bearer for REST.
  Future<void> tokenChanged() => sync();

  /// Tear down immediately during logout/account switch before tokens change.
  Future<void> disconnect() =>
      service.updateSession(token: null, foreground: false);

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) =>
      unawaited(sync());

  Future<void> dispose() async {
    _disposed = true;
    _generation++;
    WidgetsBinding.instance.removeObserver(this);
    await service.dispose();
  }
}
