import 'package:findmyra_mobile/core/push/push_messaging_service.dart';
import 'package:findmyra_mobile/core/push/push_providers.dart';
import 'package:findmyra_mobile/features/profile/presentation/profile_screen.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'push_messaging_test.dart' show FakePushGateway, FakePushTokenApi;

void main() {
  testWidgets('profile explicit opt-in registers without exposing token',
      (tester) async {
    final api = FakePushTokenApi();
    final service = PushMessagingService(
        gateway: FakePushGateway(
            token: 'never-show-private-token', permissionGranted: true),
        tokenApi: api,
        isAuthenticated: () => true,
        platformOverride: 'Android');
    await tester.pumpWidget(ProviderScope(overrides: [
      pushMessagingServiceProvider.overrideWithValue(service),
    ], child: const MaterialApp(home: ProfileScreen())));
    final button = find.text('Enable notifications');
    await tester.scrollUntilVisible(button, 250);
    await tester.drag(find.byType(ListView), const Offset(0, -180));
    await tester.pumpAndSettle();
    await tester.tap(button);
    await tester.pumpAndSettle();
    expect(api.registerCalls, 1);
    expect(find.textContaining('never-show-private-token'), findsNothing);
    await tester.pumpWidget(const SizedBox.shrink());
    await tester.runAsync(service.dispose);
  });
}
