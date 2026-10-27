import 'dart:async';
import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:findmyra_mobile/features/communication/data/live_chat_controller.dart';
import 'package:findmyra_mobile/features/communication/data/chat_models.dart';
import 'package:findmyra_mobile/core/realtime/chat_realtime_service.dart';

ChatMessage message(String id, String body, {DateTime? at}) => ChatMessage(
    id: id,
    body: body,
    senderDisplayName: 'Resident',
    senderId: 'sender',
    createdAt: at ?? DateTime.utc(2026));

void main() {
  test('incoming visible conversation replaces edits and deduplicates IDs',
      () async {
    final events = StreamController<ChatChange>.broadcast(sync: true);
    var result = [message('one', 'old')];
    final controller = LiveMessagesController('chat', events.stream,
        ({ChatMessage? before}) async => result);
    controller.setVisible(true);
    await controller.refresh();
    result = [message('one', 'edited'), message('two', 'new')];
    events.add(const ChatChange(conversationId: 'chat', messageId: 'one'));
    await Future<void>.delayed(Duration.zero);
    events.add(const ChatChange(conversationId: 'chat', messageId: 'two'));
    await Future<void>.delayed(Duration.zero);
    expect(controller.state.requireValue.map((m) => m.body), ['edited', 'new']);
    controller.dispose();
    await events.close();
  });

  test('hidden conversation defers catchup until visible', () async {
    final events = StreamController<ChatChange>.broadcast(sync: true);
    var loads = 0;
    var result = [message('one', 'old')];
    final controller = LiveMessagesController('chat', events.stream,
        ({ChatMessage? before}) async {
      loads++;
      return result;
    });
    controller.setVisible(true);
    await controller.refresh();
    final afterInitial = loads;
    controller.setVisible(false);
    result = [message('one', 'edited')];
    events.add(const ChatChange(conversationId: 'chat', messageId: 'one'));
    await Future<void>.delayed(Duration.zero);
    expect(loads, afterInitial);
    controller.setVisible(true);
    await Future<void>.delayed(Duration.zero);
    expect(controller.state.requireValue.single.body, 'edited');
    controller.dispose();
    await events.close();
  });

  test('loadOlder merges without clearing newer messages', () async {
    final events = StreamController<ChatChange>.broadcast(sync: true);
    final latest = List.generate(
      50,
      (i) => message('n$i', 'newer',
          at: DateTime.utc(2026, 1, 2).add(Duration(seconds: i))),
    );
    final older = message('a', 'older', at: DateTime.utc(2026, 1, 1));
    final controller = LiveMessagesController('chat', events.stream,
        ({ChatMessage? before}) async {
      if (before == null) return latest;
      return [older];
    });
    controller.setVisible(true);
    await controller.refresh();
    await controller.loadOlder();
    expect(controller.state.requireValue.first.id, 'a');
    expect(controller.state.requireValue.length, 51);
    controller.dispose();
    await events.close();
  });

  test('denied conversation clears retained messages', () async {
    final events = StreamController<ChatChange>.broadcast(sync: true);
    var fail = false;
    final controller = LiveMessagesController('chat', events.stream,
        ({ChatMessage? before}) async {
      if (fail) {
        throw DioException(
          requestOptions: RequestOptions(path: '/messages'),
          response: Response(
              requestOptions: RequestOptions(path: '/messages'),
              statusCode: 403),
        );
      }
      return [message('one', 'secret')];
    });
    controller.setVisible(true);
    await controller.refresh();
    fail = true;
    events.add(const ChatChange(conversationId: 'chat', messageId: 'one'));
    await Future<void>.delayed(Duration.zero);
    expect(controller.state.hasError, isTrue);
    controller.dispose();
    await events.close();
  });
}
