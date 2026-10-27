import 'dart:async';
import 'package:signalr_netcore/signalr_client.dart';
import 'chat_realtime_service.dart';

class SignalRChatGateway implements ChatRealtimeGateway {
  SignalRChatGateway(String baseUrl) : _url = '${baseUrl.replaceAll(RegExp(r'/+$'), '')}/hubs/messaging';
  final String _url;
  HubConnection? _hub;
  final _changes = StreamController<ChatChange>.broadcast(sync: true);
  final _closed = StreamController<void>.broadcast(sync: true);
  @override
  Stream<ChatChange> get changes => _changes.stream;
  @override
  Stream<void> get closed => _closed.stream;

  @override
  Future<void> start(String token) async {
    final hub = HubConnectionBuilder().withUrl(_url,
      options: HttpConnectionOptions(
        transport: HttpTransportType.WebSockets,
        accessTokenFactory: () async => token,
        logMessageContent: false,
      ),
    ).build();
    _hub = hub;
    hub.on('ChatChanged', (arguments) {
      if (arguments == null || arguments.isEmpty || arguments.first is! Map) return;
      final data = arguments.first as Map;
      final id = data['conversationId'];
      if (id is! String || id.isEmpty) return;
      _changes.add(ChatChange(conversationId: id,
        messageId: data['messageId'] as String?,
        changeType: data['changeType'] as String?,
        updatedAt: DateTime.tryParse(data['updatedAt']?.toString() ?? ''),
      ));
    });
    hub.onclose(({error}) { if (!_closed.isClosed) _closed.add(null); });
    await hub.start();
  }
  @override
  Future<void> stop() async {
    final hub = _hub;
    _hub = null;
    hub?.off('ChatChanged');
    await hub?.stop();
  }
  @override
  Future<void> dispose() async {
    await stop();
    await _changes.close();
    await _closed.close();
  }
}
