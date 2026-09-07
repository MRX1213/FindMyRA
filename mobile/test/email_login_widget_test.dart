import 'package:findmyra_mobile/features/auth/presentation/email_login_card.dart';
import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('school email login requests and verifies a six digit code',
      (tester) async {
    String? requestedEmail;
    String? verifiedCode;

    await tester.pumpWidget(MaterialApp(
      home: Scaffold(
        body: SchoolEmailLoginCard(
          isLoading: false,
          onRequestCode: (email) async {
            requestedEmail = email;
            return const EmailCodeChallenge(
              challengeId: 'challenge-1',
              message: 'If eligible, a code will arrive.',
            );
          },
          onVerifyCode: (challengeId, email, code) async {
            expect(challengeId, 'challenge-1');
            expect(email, 'student@example.edu');
            verifiedCode = code;
          },
        ),
      ),
    ));

    await tester.enterText(
        find.byKey(const Key('school-email-field')), 'student@example.edu');
    await tester.tap(find.text('Email me a code'));
    await tester.pumpAndSettle();

    expect(requestedEmail, 'student@example.edu');
    expect(find.text('Enter your 6-digit code'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('email-code-field')), '123456');
    await tester.tap(find.text('Sign in'));
    await tester.pumpAndSettle();

    expect(verifiedCode, '123456');
  });
}
