import 'dart:async';
import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:findmyra_mobile/core/realtime/chat_realtime_service.dart';
import 'chat_models.dart';

typedef MessageLoader = Future<List<ChatMessage>> Function({ChatMessage? before});

class LiveMessagesController extends StateNotifier<AsyncValue<List<ChatMessage>>> {
  LiveMessagesController(this.id, Stream<ChatChange> changes, this.load)
      : super(const AsyncLoading()) {
    _subscription = changes.listen((event) {
      if (event.isCatchUp || event.conversationId == id) {
        _dirty = true;
        if (_visible) unawaited(refresh(messageId: event.messageId));
      }
    });
  }
  final String id;
  final MessageLoader load;
  late final StreamSubscription<ChatChange> _subscription;
  bool _visible = false;
  bool _dirty = true;
  bool _denied = false;
  bool _loadingOlder = false;
  bool hasMore = true;
  Object? refreshError;
  Future<void>? _inFlight;
  final Set<String> _hinted = {};

  void setVisible(bool visible) {
    final becameVisible = visible && !_visible;
    _visible = visible;
    if (becameVisible && !_denied) unawaited(refresh());
  }

  Future<void> refresh({String? messageId}) {
    if (_denied || !mounted) return Future.value();
    if (messageId != null) _hinted.add(messageId);
    _dirty = true;
    if (_inFlight != null) return _inFlight!;
    final work = _refresh();
    _inFlight = work;
    return work.whenComplete(() => _inFlight = null);
  }

  Future<void> _refresh() async {
    do {
      _dirty = false;
      final hints = Set<String>.of(_hinted);
      _hinted.clear();
      try {
        final page = await load();
        if (!mounted) return;
        final existing = state.valueOrNull ?? [];
        // An edit hint can refer to loaded history outside the latest window.
        // Fetch the bounded window immediately before its successor tuple.
        final older = <ChatMessage>[];
        for (final hint in hints) {
          final index = existing.indexWhere((m) => m.id == hint);
          if (index >= 0 && index + 1 < existing.length && !page.any((m) => m.id == hint)) {
            older.addAll(await load(before: existing[index + 1]));
          }
        }
        if (!mounted) return;
        // A full latest window means older history may exist; never infer from
        // the merged on-screen count after dedupe.
        if (existing.isEmpty) hasMore = page.length >= 50;
        final merged = {for (final message in existing) message.id: message};
        for (final message in [...older, ...page]) {
          merged[message.id] = message;
        }
        final sorted = merged.values.toList()
          ..sort((a, b) {
            final order = a.createdAt.compareTo(b.createdAt);
            return order == 0 ? a.id.compareTo(b.id) : order;
          });
        refreshError = null;
        state = AsyncData(sorted);
      } catch (error, stack) {
        if (!mounted) return;
        if (_isDenied(error)) {
          _denied = true;
          _hinted.clear();
          state = AsyncError(error, stack); // Never retain inaccessible content.
        } else {
          refreshError = error;
          if (!state.hasValue) {
            state = AsyncError(error, stack);
          } else {
            state = AsyncData(state.requireValue);
          }
        }
        return; // No event-driven retry loop on failed REST requests.
      }
    } while (_dirty && _visible && mounted && !_denied);
  }

  Future<void> loadOlder() async {
    if (_loadingOlder || _denied || !hasMore || !state.hasValue) return;
    if (_inFlight != null) await _inFlight;
    if (!mounted || _denied) return;
    final items = state.requireValue;
    if (items.isEmpty) return;
    _loadingOlder = true;
    final work = _older(items.first);
    _inFlight = work;
    try { await work; } finally { _loadingOlder = false; _inFlight = null; }
    if (_dirty && _visible && mounted) await refresh();
  }

  Future<void> _older(ChatMessage before) async {
    try {
      final page = await load(before: before);
      if (!mounted) return;
      hasMore = page.length == 50;
      final merged = {for (final m in page) m.id: m,
        for (final m in state.requireValue) m.id: m};
      final sorted = merged.values.toList()..sort((a,b) {
        final order = a.createdAt.compareTo(b.createdAt);
        return order == 0 ? a.id.compareTo(b.id) : order;
      });
      state = AsyncData(sorted);
    } catch (error, stack) {
      if (!mounted) return;
      if (_isDenied(error)) { _denied = true; state = AsyncError(error, stack); }
      else { refreshError = error; state = AsyncData(state.requireValue); }
    }
  }

  bool _isDenied(Object error) => error is DioException &&
      [401,403,404].contains(error.response?.statusCode);

  @override
  void dispose() {
    unawaited(_subscription.cancel());
    super.dispose();
  }
}
