import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/features/auth/presentation/dev_login_screen.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:findmyra_mobile/core/auth/auth_providers.dart';

void main() {
  testWidgets('demo accounts stay hidden when enableDevLogin is false',
      (tester) async {
    await tester.pumpWidget(ProviderScope(
      overrides: [
        appConfigProvider.overrideWithValue(
          AppConfig(
            apiBaseUrl: 'http://localhost:8080',
            enableDevLogin: false,
          ),
        ),
      ],
      child: const MaterialApp(home: DevLoginScreen()),
    ));
    await tester.pumpAndSettle();

    expect(find.text('Welcome'), findsOneWidget);
    expect(find.text('Send Code'), findsOneWidget);
    expect(find.text('Demonstration access'), findsNothing);
    expect(find.text('Demo accounts are unavailable'), findsNothing);
    expect(find.text('Choose your demo role'), findsNothing);
  });
}
