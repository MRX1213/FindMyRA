import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/auth/auth_repository.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/core/push/push_messaging_service.dart';
import 'package:findmyra_mobile/core/push/push_providers.dart';
import 'package:findmyra_mobile/main.dart';
import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';
import 'package:findmyra_mobile/core/routing/app_router.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

import 'push_messaging_test.dart' show FakePushGateway, FakePushTokenApi;

class HookAuthController extends AuthController {
  HookAuthController()
      : super(AuthRepository(
          config: AppConfig(
              apiBaseUrl: 'https://example.invalid', enableDevLogin: false),
          dio: Dio(),
        ));
  @override
  Future<void> bootstrap() async {}
  void signIn() => state = const AuthState(isAuthenticated: true);
}

void main() {
  testWidgets('app starts push once and registers after authentication',
      (tester) async {
    final auth = HookAuthController();
    final api = FakePushTokenApi();
    final gateway =
        FakePushGateway(token: 'private-token', permissionGranted: true);
    final service = PushMessagingService(
        gateway: gateway,
        tokenApi: api,
        isAuthenticated: () => auth.state.isAuthenticated,
        platformOverride: 'Android');
    await tester.pumpWidget(ProviderScope(overrides: [
      routerProvider.overrideWith((ref) => GoRouter(routes: [
            GoRoute(path: '/', builder: (_, __) => const SizedBox.shrink()),
          ])),
      authControllerProvider.overrideWith((ref) => auth),
      pushMessagingServiceProvider.overrideWithValue(service),
    ], child: const FindMyRaApp()));
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 100));
    expect(service.state.isClientConfigured, isTrue);
    expect(api.registerCalls, 0);
    auth.signIn();
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 100));
    expect(api.registerCalls, 1);
    tester.binding.handleAppLifecycleStateChanged(AppLifecycleState.paused);
    tester.binding.handleAppLifecycleStateChanged(AppLifecycleState.resumed);
    await tester.pump();
    expect(api.registerCalls, 2);
    await tester.pumpWidget(const SizedBox.shrink());
    // Stream cancellation completes outside the widget fake-async clock.
    await tester.runAsync(service.dispose);
  });
}
