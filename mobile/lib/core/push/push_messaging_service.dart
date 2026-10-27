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

  Future<PushSetupState>? _starting;
  bool _started = false;
  bool _suspended = false;
  int _session = 0;
  PushIncomingMessage? _pendingTap;
  Future<void> _tokenWork = Future.value();

  Future<PushSetupState> start({bool requestPermission = true}) {
    if (_started) return _registerCurrentToken().then((_) => _state);
    return _starting ??= _start(requestPermission).catchError((Object _) {
      return _state = PushSetupState(
          isClientConfigured: _state.isClientConfigured,
          isActive: false,
          statusMessage: 'Notifications unavailable. Try enabling them again.');
    }).whenComplete(() => _starting = null);
  }

  Future<PushSetupState> _start(bool requestPermission) async {
    final session = _session;
    _state = await _gateway.initialize();
    if (!_state.isActive || session != _session || _suspended) {
      return _state;
    }

    final permitted = requestPermission
        ? await _gateway.requestPermission()
        : await _gateway.hasPermission();
    if (session != _session || _suspended) return _state;
    if (!permitted) {
      _pendingTap ??= await _gateway.getInitialMessage();
      _state = const PushSetupState(
        isClientConfigured: true,
        isActive: false,
        statusMessage:
            'Enable notifications to allow device alerts. If denied, use Android app settings.',
      );
      return _state;
    }

    _started = true;
    _subscriptions.add(_gateway.onTokenRefresh.listen((token) async {
      if (!_isAuthenticated()) {
        return;
      }
      await _registerToken(token);
    }));

    // Foreground: do not present a second local notification banner.
    // In-app inbox already holds the durable row; only count a silent signal.
    _subscriptions.add(_gateway.onForegroundMessage.listen((_) {
      if (!_suspended && _isAuthenticated()) _foregroundSignalCount += 1;
    }));

    _subscriptions.add(_gateway.onMessageOpenedApp.listen(_handleTap));
    final initial = await _gateway.getInitialMessage();
    if (initial != null) {
      _handleTap(initial);
    }
    await _registerCurrentToken();

    return _state;
  }

  Future<void> onAuthenticated() async {
    _suspended = false;
    if (_starting != null) await _starting;
    if (!_started) {
      await start(requestPermission: false);
    } else {
      await _registerCurrentToken();
    }
    final pending = _pendingTap;
    _pendingTap = null;
    if (pending != null) _handleTap(pending);
  }

  Future<void> onLogoutOrAccountSwitch() async {
    _suspended = true;
    _session++;
    _pendingTap = null;
    if (_starting != null) await _starting;
    await _tokenWork;
    await _tokenApi.unlinkCurrentDevice();
    try {
      await _gateway.revokeToken();
    } catch (_) {}
    await dispose();
    _state = PushSetupState(
        isClientConfigured: _state.isClientConfigured,
        isActive: false,
        statusMessage: "Notifications unlinked from this account.");
  }

  Future<void> dispose() async {
    for (final sub in _subscriptions) {
      await sub.cancel();
    }
    _subscriptions.clear();
    _started = false;
  }

  Future<void> _registerCurrentToken() async {
    if (_suspended || !_isAuthenticated()) {
      return;
    }
    final session = _session;
    String? token;
    try {
      token = await _gateway.getToken();
    } catch (_) {
      return;
    }
    if (session != _session || _suspended) return;
    if (token == null || token.isEmpty) {
      return;
    }
    await _registerToken(token);
  }

  Future<void> _registerToken(String token) {
    final session = _session;
    return _tokenWork = _tokenWork.then((_) async {
      if (_suspended || session != _session || !_isAuthenticated()) return;
      await _sendToken(token);
    });
  }

  Future<void> _sendToken(String token) async {
    final platform = _platformOverride ?? _platformLabel();
    if (platform == null) {
      return;
    }
    try {
      final result = await _tokenApi.register(platform: platform, token: token);
      _state = PushSetupState(
          isClientConfigured: true,
          isActive: _started,
          statusMessage: !result.registered
              ? 'Device registration was not accepted. Try again.'
              : result.pushDeliveryEnabled
                  ? 'Device registered for notifications.'
                  : 'Device registered; server push delivery is disabled.');
    } catch (_) {
      // Never log Dio errors: request data may contain private tokens.
      _state = PushSetupState(
          isClientConfigured: true,
          isActive: _started,
          statusMessage:
              'Device registration failed. Try enabling notifications again.');
    }
  }

  void _handleTap(PushIncomingMessage message) {
    if (_suspended) return;
    if (!_isAuthenticated()) {
      _pendingTap = message;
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
