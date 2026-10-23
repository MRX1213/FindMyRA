import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/auth/auth_repository.dart';
import 'package:findmyra_mobile/core/auth/staff_access.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/core/theme/app_theme.dart';
import 'package:findmyra_mobile/features/admin/data/admin_user_models.dart';
import 'package:findmyra_mobile/features/admin/data/admin_user_providers.dart';
import 'package:findmyra_mobile/features/admin/data/admin_user_repository.dart';
import 'package:findmyra_mobile/features/admin/presentation/owner_users_screen.dart';
import 'package:findmyra_mobile/features/auth/presentation/dev_login_screen.dart';
import 'package:findmyra_mobile/features/housing_confirmation/data/housing_confirmation_models.dart';
import 'package:findmyra_mobile/features/housing_confirmation/data/housing_confirmation_providers.dart';
import 'package:findmyra_mobile/features/housing_confirmation/data/housing_confirmation_repository.dart';
import 'package:findmyra_mobile/features/housing_confirmation/presentation/housing_confirmation_screen.dart';
import 'package:findmyra_mobile/features/profile/presentation/profile_screen.dart';
import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

final _config = AppConfig(apiBaseUrl: 'http://localhost:8080');

CurrentUser _user(String role, {bool isOwner = false}) => CurrentUser(
      id: 'u1',
      universityUserId: 'x',
      email: 'u@example.edu',
      displayName: 'Test $role',
      role: role,
      isActive: true,
      needsOnboarding: false,
      isOnboardingComplete: true,
      isOwner: isOwner,
    );

class _FakeAuthController extends AuthController {
  _FakeAuthController(CurrentUser user) : super(AuthRepository(config: _config)) {
    state = AuthState(isAuthenticated: true, currentUser: user);
  }
}

class _FakeConfirmationRepository extends HousingConfirmationRepository {
  _FakeConfirmationRepository(this.items)
      : super(config: _config, authRepository: AuthRepository(config: _config));

  final List<PendingHousingConfirmation> items;
  final confirmed = <Map<String, String?>>[];
  final rejected = <String>[];

  @override
  Future<List<PendingHousingConfirmation>> fetchPending() async => items;

  @override
  Future<void> confirm({
    required String userId,
    required String expectedUpdatedAt,
    String? sectionId,
  }) async {
    confirmed.add({
      'userId': userId,
      'expectedUpdatedAt': expectedUpdatedAt,
      'sectionId': sectionId,
    });
  }

  @override
  Future<void> reject({
    required String userId,
    required String expectedUpdatedAt,
  }) async {
    rejected.add(userId);
  }
}

class _FakeAdminRepository extends AdminUserRepository {
  _FakeAdminRepository()
      : super(config: _config, authRepository: AuthRepository(config: _config));

  @override
  Future<AdminUserPage> fetchUsers({
    String search = '',
    int page = 1,
    int pageSize = 20,
  }) async =>
      const AdminUserPage(
        items: [
          AdminUserSummary(
            id: 's1',
            email: 'student@example.edu',
            displayName: 'Sam Student',
            role: 'Student',
            isActive: true,
          ),
        ],
        page: 1,
        pageSize: 20,
        totalCount: 1,
      );
}

PendingHousingConfirmation _pending({List<CandidateSection>? sections}) =>
    PendingHousingConfirmation(
      userId: 'student-1',
      displayName: 'Pat Resident',
      email: 'pat@example.edu',
      selfReportedHousing: 'Towers B 3',
      updatedAt: '2026-10-20T12:00:00.1234567Z',
      mappingStatus: 'Ambiguous',
      candidateSections: sections ??
          const [
            CandidateSection(
              sectionId: 'sec-a',
              sectionName: 'Section A',
              floor: 3,
              residenceHallId: 'hall-1',
              residenceHallName: 'Towers',
            ),
            CandidateSection(
              sectionId: 'sec-b',
              sectionName: 'Section B',
              floor: 3,
              residenceHallId: 'hall-1',
              residenceHallName: 'Towers',
            ),
          ],
    );

Widget _app(Widget home, List<Override> overrides) => ProviderScope(
      overrides: overrides,
      child: MaterialApp(theme: AppTheme.light(), home: home),
    );

void main() {
  test('staff access helpers gate on isOwner and RA/RD', () {
    expect(canManageUsers(_user('HousingAdmin')), isFalse);
    expect(canManageUsers(_user('HousingAdmin', isOwner: true)), isTrue);
    expect(canManageUsers(null), isFalse);
    expect(canConfirmHousing(_user('RA')), isTrue);
    expect(canConfirmHousing(_user('RD')), isTrue);
    expect(canConfirmHousing(_user('HousingAdmin')), isFalse);
    expect(canConfirmHousing(_user('HousingAdmin', isOwner: true)), isTrue);
    expect(canConfirmHousing(_user('Student')), isFalse);
  });

  testWidgets('login shows non-official alpha label', (tester) async {
    await tester.pumpWidget(_app(const DevLoginScreen(), [
      appConfigProvider.overrideWithValue(_config),
    ]));
    await tester.pumpAndSettle();

    expect(find.text('Alpha testing — not official'), findsOneWidget);
    expect(find.textContaining('not approved by the university'),
        findsOneWidget);
  });

  testWidgets('profile hides owner UI for non-owner HousingAdmin',
      (tester) async {
    await tester.pumpWidget(_app(const ProfileScreen(), [
      authControllerProvider
          .overrideWith((ref) => _FakeAuthController(_user('HousingAdmin'))),
    ]));
    await tester.pumpAndSettle();

    expect(find.text('User administration'), findsNothing);
    expect(find.text('Housing confirmations'), findsNothing);
    await tester.scrollUntilVisible(
      find.text('Alpha testing — not official'),
      200,
      scrollable: find.byType(Scrollable).first,
    );
    expect(find.text('Alpha testing — not official'), findsOneWidget);
  });

  testWidgets('profile shows owner UI for owner', (tester) async {
    await tester.pumpWidget(_app(const ProfileScreen(), [
      authControllerProvider.overrideWith(
          (ref) => _FakeAuthController(_user('HousingAdmin', isOwner: true))),
    ]));
    await tester.pumpAndSettle();

    expect(find.text('User administration'), findsOneWidget);
    expect(find.text('Housing confirmations'), findsOneWidget);
  });

  testWidgets('profile shows housing confirmations for RA only',
      (tester) async {
    await tester.pumpWidget(_app(const ProfileScreen(), [
      authControllerProvider
          .overrideWith((ref) => _FakeAuthController(_user('RA'))),
    ]));
    await tester.pumpAndSettle();

    expect(find.text('Housing confirmations'), findsOneWidget);
    expect(find.text('User administration'), findsNothing);
  });

  testWidgets('owner users screen blocks non-owners', (tester) async {
    await tester.pumpWidget(_app(const OwnerUsersScreen(), [
      authControllerProvider
          .overrideWith((ref) => _FakeAuthController(_user('HousingAdmin'))),
      adminUserRepositoryProvider.overrideWithValue(_FakeAdminRepository()),
    ]));
    await tester.pumpAndSettle();

    expect(find.text('Only the owner can manage users.'), findsOneWidget);
    expect(find.text('Sam Student'), findsNothing);
  });

  testWidgets('owner users screen lists users for owner', (tester) async {
    await tester.pumpWidget(_app(const OwnerUsersScreen(), [
      authControllerProvider.overrideWith(
          (ref) => _FakeAuthController(_user('HousingAdmin', isOwner: true))),
      adminUserRepositoryProvider.overrideWithValue(_FakeAdminRepository()),
    ]));
    await tester.pumpAndSettle();

    expect(find.text('Sam Student'), findsOneWidget);
    expect(find.text('Create user'), findsOneWidget);
  });

  testWidgets('RA sees pending confirmation and confirms chosen section',
      (tester) async {
    final repo = _FakeConfirmationRepository([_pending()]);
    await tester.pumpWidget(_app(const HousingConfirmationScreen(), [
      authControllerProvider
          .overrideWith((ref) => _FakeAuthController(_user('RA'))),
      housingConfirmationRepositoryProvider.overrideWithValue(repo),
    ]));
    await tester.pumpAndSettle();

    expect(find.text('Pat Resident'), findsOneWidget);
    await tester.tap(find.text('Confirm'));
    await tester.pumpAndSettle();

    // Ambiguous: section picker must be answered before confirming.
    expect(find.text('Choose a section'), findsOneWidget);
    final confirmButton = find.widgetWithText(FilledButton, 'Confirm housing');
    expect(tester.widget<FilledButton>(confirmButton).onPressed, isNull);

    await tester.tap(find.text('Towers • Section B • Floor 3'));
    await tester.pumpAndSettle();
    await tester.tap(confirmButton);
    await tester.pumpAndSettle();

    expect(repo.confirmed, hasLength(1));
    expect(repo.confirmed.single['sectionId'], 'sec-b');
    expect(repo.confirmed.single['userId'], 'student-1');
    expect(repo.confirmed.single['expectedUpdatedAt'],
        '2026-10-20T12:00:00.1234567Z');
  });

  testWidgets('reject asks for confirmation before calling API',
      (tester) async {
    final repo = _FakeConfirmationRepository([
      _pending(sections: const [
        CandidateSection(
          sectionId: 'sec-a',
          sectionName: 'Section A',
          residenceHallId: 'hall-1',
          residenceHallName: 'Towers',
        ),
      ]),
    ]);
    await tester.pumpWidget(_app(const HousingConfirmationScreen(), [
      authControllerProvider
          .overrideWith((ref) => _FakeAuthController(_user('RD'))),
      housingConfirmationRepositoryProvider.overrideWithValue(repo),
    ]));
    await tester.pumpAndSettle();

    await tester.tap(find.text('Reject'));
    await tester.pumpAndSettle();
    expect(find.text('Reject housing?'), findsOneWidget);
    expect(repo.rejected, isEmpty);

    await tester.tap(find.widgetWithText(FilledButton, 'Reject'));
    await tester.pumpAndSettle();
    expect(repo.rejected, ['student-1']);
  });

  testWidgets('non-owner HousingAdmin cannot use confirmation screen',
      (tester) async {
    final repo = _FakeConfirmationRepository([_pending()]);
    await tester.pumpWidget(_app(const HousingConfirmationScreen(), [
      authControllerProvider
          .overrideWith((ref) => _FakeAuthController(_user('HousingAdmin'))),
      housingConfirmationRepositoryProvider.overrideWithValue(repo),
    ]));
    await tester.pumpAndSettle();

    expect(find.text('Pat Resident'), findsNothing);
    expect(find.textContaining('not available for your role'), findsOneWidget);
  });

  test('pending confirmation parses contract JSON', () {
    final item = PendingHousingConfirmation.fromJson({
      'userId': 'u',
      'displayName': 'D',
      'email': 'e@x.edu',
      'selfReportedHousing': 'Towers',
      'updatedAt': '2026-10-20T12:00:00Z',
      'mappingStatus': 'Ambiguous',
      'candidateSections': [
        {
          'sectionId': 's',
          'sectionName': 'A',
          'floor': 2,
          'residenceHallId': 'h',
          'residenceHallName': 'Hall',
        },
      ],
    });
    expect(item.candidateSections.single.label, 'Hall • A • Floor 2');
    expect(item.isAmbiguous, isFalse);
  });
}
