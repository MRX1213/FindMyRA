import 'dart:async';

import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/push/push_messaging_gateway.dart';
import 'package:findmyra_mobile/core/push/push_messaging_service.dart';
import 'package:findmyra_mobile/core/push/push_models.dart';
import 'package:findmyra_mobile/core/push/push_token_api.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  group('NotificationCopyTexts', () {
    test('matches exact privacy-safe bodies', () {
      expect(NotificationCopyTexts.chatBody, 'You have new message');
      expect(NotificationCopyTexts.supplySubmittedBody, 'You have new request');
      expect(NotificationCopyTexts.supplyFulfilledBody,
          'Your request was fulfilled');
      expect(NotificationCopyTexts.chatTitle, 'New message');
      expect(NotificationCopyTexts.supplySubmittedTitle, 'New request');
      expect(NotificationCopyTexts.supplyFulfilledTitle, 'Request update');
    });
  });

  group('resolvePushLocation', () {
    test('maps deep links to shell routes', () {
      expect(
        resolvePushLocation(
            '/communication/aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee'),
        '/communication',
      );
      expect(
        resolvePushLocation('/requests/11111111-2222-3333-4444-555555555555'),
        '/requests',
      );
      expect(resolvePushLocation('/unknown'), isNull);
    });
  });

  group('PushMessagingService', () {
    test('disabled gateway never crashes and does not register tokens',
        () async {
      final api = FakePushTokenApi();
      final service = PushMessagingService(
        gateway: const DisabledPushMessagingGateway(),
        tokenApi: api,
        isAuthenticated: () => true,
        platformOverride: 'Android',
      );

      final state = await service.start();
      expect(state.isActive, isFalse);
      expect(state.isClientConfigured, isFalse);
      expect(api.registerCalls, 0);
      await service.dispose();
    });

    test('registers token, unlinks on logout, ignores tap when unauthenticated',
        () async {
      final api = FakePushTokenApi();
      final navigations = <String>[];
      var authenticated = true;
      final gateway = FakePushGateway(
        token: 'fcm-token-1',
        permissionGranted: true,
      );

      final service = PushMessagingService(
        gateway: gateway,
        tokenApi: api,
        isAuthenticated: () => authenticated,
        onNavigate: navigations.add,
        platformOverride: 'Android',
      );

      final state = await service.start();
      expect(state.isActive, isTrue);
      expect(api.registerCalls, 1);
      expect(api.lastPlatform, 'Android');
      expect(api.lastToken, 'fcm-token-1');

      gateway.emitForeground(
        const PushIncomingMessage(
          data: {'deepLinkPath': '/requests/abc'},
          title: 'Request update',
          body: 'Your request was fulfilled',
        ),
      );
      // Broadcast streams deliver asynchronously, just like FlutterFire.
      await Future<void>.delayed(Duration.zero);
      expect(service.foregroundSignalCount, 1);
      expect(navigations, isEmpty);

      gateway.emitOpened(
        const PushIncomingMessage(
          data: {'deepLinkPath': '/communication/abc'},
        ),
      );
      await Future<void>.delayed(Duration.zero);
      expect(navigations, ['/communication']);

      authenticated = false;
      gateway.emitOpened(
        const PushIncomingMessage(
          data: {'deepLinkPath': '/requests/abc'},
        ),
      );
      await Future<void>.delayed(Duration.zero);
      expect(navigations, ['/communication']);

      await service.onLogoutOrAccountSwitch();
      expect(api.unlinkCalls, 1);
      await service.dispose();
    });

    test('concurrent starts install one foreground listener', () async {
      final gateway =
          FakePushGateway(token: 'private-token', permissionGranted: true);
      final service = PushMessagingService(
          gateway: gateway,
          tokenApi: FakePushTokenApi(),
          isAuthenticated: () => true,
          platformOverride: 'Android');
      await Future.wait([service.start(), service.start()]);
      gateway.emitForeground(const PushIncomingMessage(data: {}));
      await Future<void>.delayed(Duration.zero);
      expect(service.foregroundSignalCount, 1);
      await service.dispose();
    });

    test('logout revokes the private token and ignores later refresh events',
        () async {
      final gateway =
          FakePushGateway(token: 'private-token', permissionGranted: true);
      final api = FakePushTokenApi();
      final service = PushMessagingService(
          gateway: gateway,
          tokenApi: api,
          isAuthenticated: () => true,
          platformOverride: 'Android');
      await service.start();
      await service.onLogoutOrAccountSwitch();
      gateway.refresh.add('stale-private-token');
      await Future<void>.delayed(Duration.zero);
      expect(gateway.revokeCalls, 1);
      expect(api.registerCalls, 1);
      expect(api.unlinkCalls, 1);
      await service.dispose();
    });

    test('cold-start tap waits for authentication then navigates once',
        () async {
      var authenticated = false;
      final locations = <String>[];
      final gateway =
          FakePushGateway(token: 'private-token', permissionGranted: true)
            ..initial = const PushIncomingMessage(
                data: {'deepLinkPath': '/communication/abc'});
      final service = PushMessagingService(
          gateway: gateway,
          tokenApi: FakePushTokenApi(),
          isAuthenticated: () => authenticated,
          onNavigate: locations.add,
          platformOverride: 'Android');
      await service.start();
      expect(locations, isEmpty);
      authenticated = true;
      await service.onAuthenticated();
      await service.onAuthenticated();
      expect(locations, ['/communication']);
      await service.dispose();
    });

    test('PushRegistrationResult parses server disabled contract', () {
      final result = PushRegistrationResult.fromJson({
        'registered': true,
        'pushDeliveryEnabled': false,
        'setupStatus': 'Push delivery is disabled.',
      });
      expect(result.registered, isTrue);
      expect(result.pushDeliveryEnabled, isFalse);
      expect(result.setupStatus, contains('disabled'));
    });
  });
}

class FakePushTokenApi extends PushTokenApi {
  FakePushTokenApi() : super(dio: Dio());

  int registerCalls = 0;
  int unlinkCalls = 0;
  String? lastPlatform;
  String? lastToken;

  @override
  Future<PushRegistrationResult> register({
    required String platform,
    required String token,
  }) async {
    registerCalls += 1;
    lastPlatform = platform;
    lastToken = token;
    return const PushRegistrationResult(
      registered: true,
      pushDeliveryEnabled: false,
      setupStatus: 'server push disabled',
    );
  }

  @override
  Future<void> unlinkCurrentDevice() async {
    unlinkCalls += 1;
  }
}

class FakePushGateway extends PushMessagingGateway {
  FakePushGateway({
    required this.token,
    required this.permissionGranted,
  });

  final String token;
  final bool permissionGranted;
  int revokeCalls = 0;
  PushIncomingMessage? initial;
  final refresh = StreamController<String>.broadcast();

  @override
  Future<void> revokeToken() async {
    revokeCalls++;
  }

  final _foreground = StreamController<PushIncomingMessage>.broadcast();
  final _opened = StreamController<PushIncomingMessage>.broadcast();

  @override
  Future<PushSetupState> initialize() async => const PushSetupState(
        isClientConfigured: true,
        isActive: true,
        statusMessage: 'fake active',
      );

  @override
  Future<bool> requestPermission() async => permissionGranted;

  @override
  Future<bool> hasPermission() async => permissionGranted;

  @override
  Future<String?> getToken() async => token;

  @override
  Stream<String> get onTokenRefresh => refresh.stream;

  @override
  Stream<PushIncomingMessage> get onForegroundMessage => _foreground.stream;

  @override
  Stream<PushIncomingMessage> get onMessageOpenedApp => _opened.stream;

  @override
  Future<PushIncomingMessage?> getInitialMessage() async => initial;

  void emitForeground(PushIncomingMessage message) => _foreground.add(message);

  void emitOpened(PushIncomingMessage message) => _opened.add(message);
}
