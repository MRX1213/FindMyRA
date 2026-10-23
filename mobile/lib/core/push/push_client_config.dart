import 'package:findmyra_mobile/core/push/push_messaging_gateway.dart';
import 'package:findmyra_mobile/core/push/push_models.dart';

/// Compile-time Firebase client switches. No fabricated project values — leave unset
/// until real Firebase console config is supplied via `--dart-define`.
class PushClientConfig {
  const PushClientConfig({
    required this.enabled,
    this.apiKey = '',
    this.appId = '',
    this.messagingSenderId = '',
    this.projectId = '',
    this.storageBucket = '',
    this.iosBundleId = '',
  });

  final bool enabled;
  final String apiKey;
  final String appId;
  final String messagingSenderId;
  final String projectId;
  final String storageBucket;
  final String iosBundleId;

  bool get hasCompleteOptions =>
      enabled &&
      apiKey.isNotEmpty &&
      appId.isNotEmpty &&
      messagingSenderId.isNotEmpty &&
      projectId.isNotEmpty;

  static const PushClientConfig fromEnvironment = PushClientConfig(
    enabled: bool.fromEnvironment('FIREBASE_PUSH_ENABLED', defaultValue: false),
    apiKey: String.fromEnvironment('FIREBASE_API_KEY'),
    appId: String.fromEnvironment('FIREBASE_APP_ID'),
    messagingSenderId: String.fromEnvironment('FIREBASE_MESSAGING_SENDER_ID'),
    projectId: String.fromEnvironment('FIREBASE_PROJECT_ID'),
    storageBucket: String.fromEnvironment('FIREBASE_STORAGE_BUCKET'),
    iosBundleId: String.fromEnvironment('FIREBASE_IOS_BUNDLE_ID'),
  );

  PushSetupState get disabledState => const PushSetupState(
        isClientConfigured: false,
        isActive: false,
        statusMessage:
            'Firebase push client config is not supplied. App runs without FCM until dart-defines / platform files are added.',
      );
}

typedef PushGatewayFactory = PushMessagingGateway Function(PushClientConfig config);
