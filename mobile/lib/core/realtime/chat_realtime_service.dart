import 'dart:async';

/// Hints only: message bodies always come from authorized REST requests.
class ChatChange {
  const ChatChange({this.conversationId, this.messageId, this.changeType, this.updatedAt});
  final String? conversationId;
  final String? messageId;
  final String? changeType;
  final DateTime? updatedAt;
  bool get isCatchUp => conversationId == null;
}

abstract interface class ChatRealtimeGateway {
  Stream<ChatChange> get changes;
  Stream<void> get closed;
  Future<void> start(String token);
  Future<void> stop();
  Future<void> dispose();
}

/// One serialized connection owner. Retry is connection-only, never REST polling.
class ChatRealtimeService {
  ChatRealtimeService(this._gateway) {
    _events = _gateway.changes.listen((event) {
      if (_connected && _wantedToken != null && !_disposed) _changes.add(event);
    });
    _closed = _gateway.closed.listen((_) {
      _setConnected(false);
      if (!_stopping) _retry();
    });
  }
  final ChatRealtimeGateway _gateway;
  final _changes = StreamController<ChatChange>.broadcast(sync: true);
  late final StreamSubscription<ChatChange> _events;
  late final StreamSubscription<void> _closed;
  Stream<ChatChange> get changes => _changes.stream;
  final _connection = StreamController<bool>.broadcast(sync: true);
  Stream<bool> get connectionStates => _connection.stream;
  bool get isConnected => _connected;
  String? _wantedToken;
  String? _activeToken;
  bool _connected = false;
  bool _disposed = false;
  bool _stopping = false;
  int _attempt = 0;
  Timer? _timer;
  Future<void> _queue = Future.value();

  Future<void> updateSession({required String? token, required bool foreground}) {
    final wanted = foreground ? token : null;
    if (_disposed) return Future.value();
    if (_wantedToken == wanted) return _queue;
    _wantedToken = wanted;
    _timer?.cancel();
    _attempt = 0;
    return _enqueue();
  }

  Future<void> _enqueue() {
    _queue = _queue.then((_) => _reconcile());
    return _queue;
  }

  Future<void> _reconcile() async {
    if (_activeToken != null &&
        (!_connected || _activeToken != _wantedToken || _disposed)) {
      _stopping = true;
      try { await _gateway.stop(); } catch (_) { /* Already closed. */ }
      _stopping = false;
      _setConnected(false);
      _activeToken = null;
    }
    final token = _wantedToken;
    if (_disposed || token == null || _connected) return;
    _activeToken = token;
    try {
      await _gateway.start(token);
      _setConnected(true);
      _attempt = 0;
      if (_wantedToken == token && !_disposed) {
        _changes.add(const ChatChange());
      } else {
        await _reconcile();
      }
    } catch (_) {
      _setConnected(false);
      _retry();
    }
  }

  void _setConnected(bool value) {
    if (_connected == value) return;
    _connected = value;
    if (!_connection.isClosed) _connection.add(value);
  }

  void _retry() {
    if (_disposed || _wantedToken == null || _timer?.isActive == true) return;
    final seconds = 1 << (_attempt > 5 ? 5 : _attempt++);
    _timer = Timer(Duration(seconds: seconds), _enqueue);
  }

  Future<void> dispose() async {
    if (_disposed) return;
    _disposed = true;
    _wantedToken = null;
    _timer?.cancel();
    await _enqueue();
    await _events.cancel();
    await _closed.cancel();
    await _gateway.dispose();
    await _changes.close();
    await _connection.close();
  }
}
