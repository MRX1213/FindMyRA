import 'dart:async';
import 'dart:io';

import 'package:findmyra_mobile/core/push/push_messaging_gateway.dart';
import 'package:findmyra_mobile/core/push/push_models.dart';
import 'package:findmyra_mobile/core/push/push_token_api.dart';
import 'package:flutter/foundation.dart';

typedef PushNavigationHandler = void Function(String location);
typedef AuthGate = bool Function();

/// Shared Android/iOS push orchestration. Safe when FCM client config is absent.
class PushMessagingService {
  PushMessagingService({
    required PushMessagingGateway gateway,
    required PushTokenApi tokenApi,
    required AuthGate isAuthenticated,
    PushNavigationHandler? onNavigate,
    String? platformOverride,
  })  : _gateway = gateway,
        _tokenApi = tokenApi,
        _isAuthenticated = isAuthenticated,
        _onNavigate = onNavigate,
        _platformOverride = platformOverride;

  final PushMessagingGateway _gateway;
  final PushTokenApi _tokenApi;
  final AuthGate _isAuthenticated;
  final PushNavigationHandler? _onNavigate;
  final String? _platformOverride;

  final List<StreamSubscription<dynamic>> _subscriptions = [];
  PushSetupState _state = PushSetupState.disabled;
  int _foregroundSignalCount = 0;

  PushSetupState get state => _state;
  int get foregroundSignalCount => _foregroundSignalCount;

  Future<PushSetupState> start() async {
    _state = await _gateway.initialize();
    if (!_state.isActive) {
      return _state;
    }

    final permitted = await _gateway.requestPermission();
    if (!permitted) {
      _state = const PushSetupState(
        isClientConfigured: true,
        isActive: false,
        statusMessage: 'Notification permission was not granted.',
      );
      return _state;
    }

    await _registerCurrentToken();
    _subscriptions.add(_gateway.onTokenRefresh.listen((token) async {
      if (!_isAuthenticated()) {
        return;
      }
      await _registerToken(token);
    }));

    // Foreground: do not present a second local notification banner.
    // In-app inbox already holds the durable row; only count a silent signal.
    _subscriptions.add(_gateway.onForegroundMessage.listen((_) {
      _foregroundSignalCount += 1;
    }));

    _subscriptions.add(_gateway.onMessageOpenedApp.listen(_handleTap));
    final initial = await _gateway.getInitialMessage();
    if (initial != null) {
      _handleTap(initial);
    }

    return _state;
  }

  Future<void> onAuthenticated() async {
    if (!_state.isActive && _state.isClientConfigured) {
      await start();
      return;
    }
    if (_state.isActive) {
      await _registerCurrentToken();
    }
  }

  Future<void> onLogoutOrAccountSwitch() async {
    await _tokenApi.unlinkCurrentDevice();
  }

  Future<void> dispose() async {
    for (final sub in _subscriptions) {
      await sub.cancel();
    }
    _subscriptions.clear();
  }

  Future<void> _registerCurrentToken() async {
    if (!_isAuthenticated()) {
      return;
    }
    final token = await _gateway.getToken();
    if (token == null || token.isEmpty) {
      return;
    }
    await _registerToken(token);
  }

  Future<void> _registerToken(String token) async {
    final platform = _platformOverride ?? _platformLabel();
    if (platform == null) {
      return;
    }
    try {
      final result = await _tokenApi.register(platform: platform, token: token);
      if (!result.pushDeliveryEnabled) {
        _state = PushSetupState(
          isClientConfigured: _state.isClientConfigured,
          isActive: _state.isActive,
          statusMessage: result.setupStatus ??
              'Device token registered; server push delivery is still disabled.',
        );
      }
    } catch (error) {
      debugPrint('Push token registration failed: $error');
    }
  }

  void _handleTap(PushIncomingMessage message) {
    if (!_isAuthenticated()) {
      return;
    }
    final location = resolvePushLocation(message.deepLinkPath);
    if (location != null) {
      _onNavigate?.call(location);
    }
  }

  static String? _platformLabel() {
    if (kIsWeb) {
      return null;
    }
    if (Platform.isAndroid) {
      return 'Android';
    }
    if (Platform.isIOS) {
      return 'iOS';
    }
    return null;
  }
}

/// Maps server deepLinkPath values onto existing shell routes after auth recheck.
String? resolvePushLocation(String? deepLinkPath) {
  if (deepLinkPath == null || deepLinkPath.isEmpty) {
    return null;
  }
  if (deepLinkPath.startsWith('/communication')) {
    return '/communication';
  }
  if (deepLinkPath.startsWith('/requests')) {
    return '/requests';
  }
  if (deepLinkPath.startsWith('/profile')) {
    return '/profile';
  }
  return null;
}
