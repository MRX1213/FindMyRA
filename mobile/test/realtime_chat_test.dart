import 'dart:async';
import 'package:flutter_test/flutter_test.dart';
import 'package:findmyra_mobile/core/realtime/chat_realtime_service.dart';

class FakeGateway implements ChatRealtimeGateway {
  final changesController = StreamController<ChatChange>.broadcast(sync: true);
  final closedController = StreamController<void>.broadcast(sync: true);
  int starts = 0;
  int stops = 0;
  @override
  Stream<ChatChange> get changes => changesController.stream;
  @override
  Stream<void> get closed => closedController.stream;
  @override
  Future<void> start(String token) async { starts++; }
  @override
  Future<void> stop() async { stops++; }
  @override
  Future<void> dispose() async {
    await changesController.close();
    await closedController.close();
  }
}

void main() {
  test('background/logout stop events; resume and token rotation catch up', () async {
    final gateway = FakeGateway();
    final service = ChatRealtimeService(gateway);
    final events = <ChatChange>[];
    final sub = service.changes.listen(events.add);
    await service.updateSession(token: 'first', foreground: true);
    await service.updateSession(token: 'first', foreground: false);
    gateway.changesController.add(const ChatChange(conversationId: 'hidden'));
    expect(events.length, 1);
    expect(gateway.stops, 1);
    await service.updateSession(token: 'first', foreground: true);
    await service.updateSession(token: 'rotated', foreground: true);
    expect(events.where((e) => e.isCatchUp).length, 3);
    expect(gateway.starts, 3);
    await service.updateSession(token: null, foreground: true);
    expect(gateway.stops, 3);
    await sub.cancel();
    await service.dispose();
  });

  test('disconnect reconnects with bounded retry and catches up', () async {
    final gateway = FakeGateway();
    final service = ChatRealtimeService(gateway);
    final events = <ChatChange>[];
    final sub = service.changes.listen(events.add);
    await service.updateSession(token: 'token', foreground: true);
    gateway.closedController.add(null);
    await Future<void>.delayed(const Duration(milliseconds: 1100));
    expect(gateway.starts, 2);
    expect(events.length, 2);
    await sub.cancel();
    await service.dispose();
  });
  test('authenticated foreground receives events and connection catchup', () async {
    final gateway = FakeGateway();
    final service = ChatRealtimeService(gateway);
    final events = <ChatChange>[];
    final sub = service.changes.listen(events.add);
    await service.updateSession(token: 'token', foreground: true);
    gateway.changesController.add(const ChatChange(conversationId: 'visible', messageId: 'message'));
    await Future<void>.delayed(Duration.zero);
    expect(gateway.starts, 1);
    expect(events.first.isCatchUp, true);
    expect(events.last.conversationId, 'visible');
    await sub.cancel();
    await service.dispose();
  });
}
