import 'package:dio/dio.dart';
import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/core/push/firebase_push_messaging_gateway.dart';
import 'package:findmyra_mobile/core/push/push_client_config.dart';
import 'package:findmyra_mobile/core/push/push_messaging_service.dart';
import 'package:findmyra_mobile/core/push/push_token_api.dart';
import 'package:findmyra_mobile/core/routing/app_router.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

final pushTokenApiProvider = Provider<PushTokenApi>((ref) {
  final config = ref.watch(appConfigProvider);
  return PushTokenApi(
    dio: Dio(
      BaseOptions(
        baseUrl: config.apiBaseUrl,
        connectTimeout: const Duration(seconds: 10),
        receiveTimeout: const Duration(seconds: 15),
        headers: {'Accept': 'application/json'},
      ),
    ),
  );
});

final pushMessagingServiceProvider = Provider<PushMessagingService>((ref) {
  final config = PushClientConfig.fromEnvironment;
  final gateway = createDefaultPushGateway(config);
  final service = PushMessagingService(
    gateway: gateway,
    tokenApi: ref.watch(pushTokenApiProvider),
    isAuthenticated: () => ref.read(authControllerProvider).isAuthenticated,
    onNavigate: (location) {
      ref.read(routerProvider).go(location);
    },
  );
  ref.onDispose(service.dispose);
  return service;
});
