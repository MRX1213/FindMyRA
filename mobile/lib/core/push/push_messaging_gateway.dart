import 'package:findmyra_mobile/core/push/push_models.dart';

/// Abstraction over FCM so unit tests and credential-less builds never touch Firebase.
abstract class PushMessagingGateway {
  const PushMessagingGateway();
  Future<PushSetupState> initialize();

  Future<bool> requestPermission();

  Future<bool> hasPermission() async => false;

  Future<void> revokeToken() async {}

  Future<String?> getToken();

  Stream<String> get onTokenRefresh;

  /// Foreground data/notification messages. Implementations must not surface a
  /// second local banner that duplicates the in-app inbox row.
  Stream<PushIncomingMessage> get onForegroundMessage;

  Stream<PushIncomingMessage> get onMessageOpenedApp;

  Future<PushIncomingMessage?> getInitialMessage();
}

class PushIncomingMessage {
  const PushIncomingMessage({
    required this.data,
    this.title,
    this.body,
  });

  final Map<String, String> data;
  final String? title;
  final String? body;

  String? get deepLinkPath => data['deepLinkPath'];
}

/// Default gateway used when Firebase client config is not supplied.
class DisabledPushMessagingGateway extends PushMessagingGateway {
  const DisabledPushMessagingGateway({
    this.statusMessage =
        'Firebase client config is not supplied. Push stays disabled (no crash).',
  });

  final String statusMessage;

  @override
  Future<PushSetupState> initialize() async => PushSetupState(
        isClientConfigured: false,
        isActive: false,
        statusMessage: statusMessage,
      );

  @override
  Future<bool> requestPermission() async => false;

  @override
  Future<String?> getToken() async => null;

  @override
  Stream<String> get onTokenRefresh => const Stream.empty();

  @override
  Stream<PushIncomingMessage> get onForegroundMessage => const Stream.empty();

  @override
  Stream<PushIncomingMessage> get onMessageOpenedApp => const Stream.empty();

  @override
  Future<PushIncomingMessage?> getInitialMessage() async => null;
}
