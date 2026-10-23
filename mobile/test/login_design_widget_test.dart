import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/core/theme/app_theme.dart';
import 'package:findmyra_mobile/features/auth/presentation/dev_login_screen.dart';
import 'package:findmyra_mobile/features/auth/presentation/email_login_card.dart';
import 'package:findmyra_mobile/features/onboarding/presentation/student_onboarding_screen.dart';
import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:findmyra_mobile/shared/models/housing_catalog_models.dart';
import 'package:findmyra_mobile/shared/widgets/auth_shell.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:findmyra_mobile/core/auth/auth_providers.dart';

Widget _app(Widget home, {ThemeData? theme, Size size = const Size(390, 844)}) {
  return MediaQuery(
    data: MediaQueryData(size: size, textScaler: const TextScaler.linear(1)),
    child: MaterialApp(
      theme: theme ?? AppTheme.light(),
      home: home,
    ),
  );
}

void main() {
  testWidgets('login entry shows Welcome, Send Code, Create Account, and wordmark',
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
      child: _app(const DevLoginScreen()),
    ));
    await tester.pumpAndSettle();

    expect(find.text('Welcome'), findsOneWidget);
    expect(find.text('Welcome Back'), findsNothing);
    expect(find.text('Welcome to FindMyRA'), findsNothing);
    expect(
      find.text('Enter your university email to receive a one-time code.'),
      findsOneWidget,
    );
    expect(find.text('University Email'), findsOneWidget);
    expect(find.text('@pitt.edu'), findsOneWidget);
    expect(find.text('Send Code'), findsOneWidget);
    expect(find.text('OR'), findsOneWidget);
    expect(find.text('Create Account'), findsOneWidget);
    expect(find.byType(AuthShell), findsOneWidget);
    expect(find.textContaining('FindMy'), findsWidgets);
    expect(find.textContaining('Bradford'), findsOneWidget);
    expect(find.text('Email me a code'), findsNothing);
    expect(find.text('Sign in with school email'), findsNothing);
  });

  testWidgets('Create Account switches entry title/flow but still requests code',
      (tester) async {
    final requested = <String>[];

    await tester.pumpWidget(_app(
      SchoolEmailLoginCard(
        isLoading: false,
        onRequestCode: (email) async {
          requested.add(email);
          return const EmailCodeChallenge(
            challengeId: 'challenge-reg',
            message: 'If eligible, a code will arrive.',
          );
        },
        onVerifyCode: (_, __, ___) async {},
      ),
    ));

    expect(find.text('Welcome'), findsOneWidget);
    await tester.tap(find.text('Create Account'));
    await tester.pumpAndSettle();

    expect(find.text('Welcome'), findsNothing);
    expect(find.text('Create account'), findsOneWidget);
    expect(find.text('Send Code'), findsOneWidget);

    await tester.enterText(
      find.byKey(const Key('school-email-field')),
      'new.student@example.edu',
    );
    await tester.tap(find.text('Send Code'));
    await tester.pumpAndSettle();

    expect(requested, ['new.student@example.edu']);
    expect(find.byKey(const Key('email-code-field')), findsOneWidget);
  });

  testWidgets('email field does not append or duplicate @pitt.edu suffix',
      (tester) async {
    String? requestedEmail;

    await tester.pumpWidget(_app(
      SchoolEmailLoginCard(
        isLoading: false,
        onRequestCode: (email) async {
          requestedEmail = email;
          return const EmailCodeChallenge(
            challengeId: 'challenge-2',
            message: 'If eligible, a code will arrive.',
          );
        },
        onVerifyCode: (_, __, ___) async {},
      ),
    ));

    await tester.enterText(
      find.byKey(const Key('school-email-field')),
      'tester@example.edu',
    );
    await tester.tap(find.text('Send Code'));
    await tester.pumpAndSettle();

    expect(requestedEmail, 'tester@example.edu');
    expect(requestedEmail, isNot(contains('@pitt.edu@pitt.edu')));
    expect(find.text('tester@example.edu@pitt.edu'), findsNothing);
  });

  testWidgets('email-code request and verify still work after redesign',
      (tester) async {
    String? requestedEmail;
    String? verifiedCode;

    await tester.pumpWidget(_app(
      SchoolEmailLoginCard(
        isLoading: false,
        resendCooldown: Duration.zero,
        onRequestCode: (email) async {
          requestedEmail = email;
          return EmailCodeChallenge(
            challengeId: 'challenge-1',
            message: 'If eligible, a code will arrive.',
            expiresAt: DateTime.now().add(const Duration(minutes: 10)),
          );
        },
        onVerifyCode: (challengeId, email, code) async {
          expect(challengeId, 'challenge-1');
          expect(email, 'student@example.edu');
          verifiedCode = code;
        },
      ),
    ));

    await tester.enterText(
      find.byKey(const Key('school-email-field')),
      'student@example.edu',
    );
    await tester.tap(find.text('Send Code'));
    await tester.pumpAndSettle();

    expect(requestedEmail, 'student@example.edu');
    expect(find.byKey(const Key('email-code-field')), findsOneWidget);
    expect(find.text('Resend code'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('email-code-field')), '123456');
    await tester.tap(find.text('Verify code'));
    await tester.pumpAndSettle();

    expect(verifiedCode, '123456');
  });

  testWidgets('small viewport scrolls with validation error and keyboard inset',
      (tester) async {
    tester.view.physicalSize = const Size(320, 560);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    await tester.pumpWidget(
      MediaQuery(
        data: const MediaQueryData(
          size: Size(320, 560),
          viewInsets: EdgeInsets.only(bottom: 280),
          textScaler: TextScaler.linear(1.3),
        ),
        child: MaterialApp(
          theme: AppTheme.light(),
          home: SchoolEmailLoginCard(
            isLoading: false,
            onRequestCode: (_) async {
              throw Exception('network');
            },
            onVerifyCode: (_, __, ___) async {},
          ),
        ),
      ),
    );

    expect(find.text('Welcome'), findsOneWidget);
    await tester.enterText(
      find.byKey(const Key('school-email-field')),
      'not-an-email',
    );
    await tester.ensureVisible(find.byKey(const Key('send-code-button')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('send-code-button')));
    await tester.pumpAndSettle();

    expect(find.text('Enter a valid school email address.'), findsOneWidget);

    await tester.enterText(
      find.byKey(const Key('school-email-field')),
      'ok@example.edu',
    );
    await tester.ensureVisible(find.byKey(const Key('send-code-button')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('send-code-button')));
    await tester.pumpAndSettle();

    expect(find.text('Could not send a code. Try again.'), findsOneWidget);
    expect(find.byType(SingleChildScrollView), findsWidgets);
  });

  testWidgets('auth shell is reused on login and onboarding steps', (tester) async {
    await tester.pumpWidget(ProviderScope(
      overrides: [
        appConfigProvider.overrideWithValue(
          AppConfig(
            apiBaseUrl: 'http://localhost:8080',
            enableDevLogin: false,
          ),
        ),
      ],
      child: _app(const DevLoginScreen()),
    ));
    await tester.pumpAndSettle();
    expect(find.byType(AuthShell), findsOneWidget);

    await tester.pumpWidget(_app(
      StudentOnboardingScreen(
        catalog: const HousingCatalog(
          isAvailable: false,
          status: 'Pending',
          message: 'Catalog pending',
          houses: [],
        ),
        onSave: (_) async {},
      ),
    ));
    await tester.pumpAndSettle();

    expect(find.byType(AuthShell), findsOneWidget);
    expect(find.text('Complete your profile'), findsOneWidget);
    expect(find.textContaining('FindMy'), findsWidgets);
  });

  testWidgets('dark theme keeps readable auth shell contrast', (tester) async {
    await tester.pumpWidget(_app(
      SchoolEmailLoginCard(
        isLoading: false,
        onRequestCode: (_) async => const EmailCodeChallenge(
          challengeId: 'c',
          message: 'ok',
        ),
        onVerifyCode: (_, __, ___) async {},
      ),
      theme: AppTheme.dark(),
    ));
    await tester.pumpAndSettle();

    expect(find.text('Welcome'), findsOneWidget);
    expect(find.text('Send Code'), findsOneWidget);
    expect(find.byType(AuthShell), findsOneWidget);
  });
}
