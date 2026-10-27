import 'package:findmyra_mobile/core/push/firebase_push_messaging_gateway.dart';
import 'package:findmyra_mobile/core/push/push_client_config.dart';
import 'package:findmyra_mobile/core/push/push_messaging_gateway.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('Android native config is enabled without client dart-defines', () {
    debugDefaultTargetPlatformOverride = TargetPlatform.android;
    addTearDown(() => debugDefaultTargetPlatformOverride = null);
    expect(createDefaultPushGateway(PushClientConfig.fromEnvironment),
        isA<FirebasePushMessagingGateway>());
  });
  test('iOS without real config and unsupported platforms stay disabled', () {
    addTearDown(() => debugDefaultTargetPlatformOverride = null);
    for (final platform in [TargetPlatform.iOS, TargetPlatform.windows]) {
      debugDefaultTargetPlatformOverride = platform;
      expect(createDefaultPushGateway(PushClientConfig.fromEnvironment),
          isA<DisabledPushMessagingGateway>());
    }
  });
}
