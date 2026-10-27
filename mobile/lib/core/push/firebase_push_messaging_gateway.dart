import 'dart:async';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:findmyra_mobile/core/push/push_client_config.dart';
import 'package:findmyra_mobile/core/push/push_messaging_gateway.dart';
import 'package:findmyra_mobile/core/push/push_models.dart';
import 'package:flutter/foundation.dart';

/// Android uses the default app produced by the Google services Gradle plugin.
class FirebasePushMessagingGateway extends PushMessagingGateway {
  FirebasePushMessagingGateway(this._config);

  final PushClientConfig _config;
  bool _initialized = false;

  @override
  Future<PushSetupState> initialize() async {
    if (!_config.enabled) {
      return _config.disabledState;
    }

    try {
      if (Firebase.apps.isEmpty) {
        await Firebase.initializeApp(
          options: defaultTargetPlatform == TargetPlatform.android
              ? null
              : FirebaseOptions(
                  apiKey: _config.apiKey,
                  appId: _config.appId,
                  messagingSenderId: _config.messagingSenderId,
                  projectId: _config.projectId,
                  storageBucket: _config.storageBucket.isEmpty
                      ? null
                      : _config.storageBucket,
                  iosBundleId:
                      _config.iosBundleId.isEmpty ? null : _config.iosBundleId,
                ),
        );
      }
      FirebaseMessaging.onBackgroundMessage(firebaseMessagingBackgroundHandler);
      _initialized = true;
      return const PushSetupState(
        isClientConfigured: true,
        isActive: true,
        statusMessage: 'Firebase Cloud Messaging client initialized.',
      );
    } catch (_) {
      _initialized = false;
      return const PushSetupState(
        isClientConfigured: true,
        isActive: false,
        statusMessage:
            'Firebase client config was present but initialization failed. Push stays disabled.',
      );
    }
  }

  @override
  Future<bool> requestPermission() async {
    if (!_initialized) {
      return false;
    }
    final settings = await FirebaseMessaging.instance.requestPermission(
      alert: true,
      badge: true,
      sound: true,
      provisional: false,
    );
    return settings.authorizationStatus == AuthorizationStatus.authorized ||
        settings.authorizationStatus == AuthorizationStatus.provisional;
  }

  @override
  Future<bool> hasPermission() async {
    if (!_initialized) return false;
    final settings = await FirebaseMessaging.instance.getNotificationSettings();
    return settings.authorizationStatus == AuthorizationStatus.authorized ||
        settings.authorizationStatus == AuthorizationStatus.provisional;
  }

  @override
  Future<void> revokeToken() async {
    if (!_initialized) return;
    await FirebaseMessaging.instance.setAutoInitEnabled(false);
    // Backend FirebaseAdmin 3.7.0 targets Message.Token, not FID.
    // ignore: deprecated_member_use
    await FirebaseMessaging.instance.deleteToken();
  }

  @override
  Future<String?> getToken() async {
    if (!_initialized) {
      return null;
    }
    if (defaultTargetPlatform == TargetPlatform.iOS) {
      // Official FlutterFire guidance: wait for APNs token before FCM APIs on Apple.
      final apns = await FirebaseMessaging.instance.getAPNSToken();
      if (apns == null) {
        return null;
      }
    }
    await FirebaseMessaging.instance.setAutoInitEnabled(true);
    // Keep legacy registration tokens: the server uses FirebaseAdmin 3.7.0
    // Message.Token, not the newer FID registration/send contract.
    // ignore: deprecated_member_use
    return FirebaseMessaging.instance.getToken();
  }

  @override
  Stream<String> get onTokenRefresh => _initialized
      // Legacy registration-token stream matches the server's Message.Token.
      // ignore: deprecated_member_use
      ? FirebaseMessaging.instance.onTokenRefresh
      : const Stream.empty();

  @override
  Stream<PushIncomingMessage> get onForegroundMessage {
    if (!_initialized) {
      return const Stream.empty();
    }
    return FirebaseMessaging.onMessage.map(_mapMessage);
  }

  @override
  Stream<PushIncomingMessage> get onMessageOpenedApp {
    if (!_initialized) {
      return const Stream.empty();
    }
    return FirebaseMessaging.onMessageOpenedApp.map(_mapMessage);
  }

  @override
  Future<PushIncomingMessage?> getInitialMessage() async {
    if (!_initialized) {
      return null;
    }
    final message = await FirebaseMessaging.instance.getInitialMessage();
    return message == null ? null : _mapMessage(message);
  }

  static PushIncomingMessage _mapMessage(RemoteMessage message) {
    final data = <String, String>{};
    message.data.forEach((key, value) {
      data[key] = value?.toString() ?? '';
    });
    return PushIncomingMessage(
      data: data,
      title: message.notification?.title,
      body: message.notification?.body,
    );
  }
}

PushMessagingGateway createDefaultPushGateway(PushClientConfig config) {
  final supported = !kIsWeb &&
      (defaultTargetPlatform == TargetPlatform.android ||
          (defaultTargetPlatform == TargetPlatform.iOS &&
              config.hasCompleteOptions &&
              config.iosBundleId.isNotEmpty));
  if (!config.enabled || !supported) {
    return DisabledPushMessagingGateway(
        statusMessage: config.disabledState.statusMessage);
  }
  return FirebasePushMessagingGateway(config);
}

@pragma('vm:entry-point')
Future<void> firebaseMessagingBackgroundHandler(RemoteMessage message) async {
  if (Firebase.apps.isEmpty) await Firebase.initializeApp();
  // Android displays the server notification payload itself. Never log payloads,
  // navigate, register tokens, or create a duplicate local notification here.
}
