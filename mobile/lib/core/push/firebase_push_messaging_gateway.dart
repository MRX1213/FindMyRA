import 'dart:async';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:findmyra_mobile/core/push/push_client_config.dart';
import 'package:findmyra_mobile/core/push/push_messaging_gateway.dart';
import 'package:findmyra_mobile/core/push/push_models.dart';
import 'package:flutter/foundation.dart';

/// FCM gateway for Android + iOS (APNs through FCM). Only constructed when
/// [PushClientConfig.hasCompleteOptions] is true — never fabricates credentials.
class FirebasePushMessagingGateway implements PushMessagingGateway {
  FirebasePushMessagingGateway(this._config);

  final PushClientConfig _config;
  bool _initialized = false;

  @override
  Future<PushSetupState> initialize() async {
    if (!_config.hasCompleteOptions) {
      return _config.disabledState;
    }

    try {
      if (Firebase.apps.isEmpty) {
        await Firebase.initializeApp(
          options: FirebaseOptions(
            apiKey: _config.apiKey,
            appId: _config.appId,
            messagingSenderId: _config.messagingSenderId,
            projectId: _config.projectId,
            storageBucket: _config.storageBucket.isEmpty
                ? null
                : _config.storageBucket,
            iosBundleId: _config.iosBundleId.isEmpty
                ? null
                : _config.iosBundleId,
          ),
        );
      }
      _initialized = true;
      return const PushSetupState(
        isClientConfigured: true,
        isActive: true,
        statusMessage: 'Firebase Cloud Messaging client initialized.',
      );
    } catch (error, stackTrace) {
      debugPrint('FCM initialize failed; continuing without push: $error');
      debugPrint('$stackTrace');
      _initialized = false;
      return PushSetupState(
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
    return FirebaseMessaging.instance.getToken();
  }

  @override
  Stream<String> get onTokenRefresh => _initialized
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
  if (!config.hasCompleteOptions) {
    return DisabledPushMessagingGateway(statusMessage: config.disabledState.statusMessage);
  }
  return FirebasePushMessagingGateway(config);
}
