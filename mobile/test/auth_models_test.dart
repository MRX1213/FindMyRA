import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('AuthTokens parses API response', () {
    final tokens = AuthTokens.fromJson({
      'accessToken': 'access',
      'refreshToken': 'refresh',
      'accessTokenExpiresAt': '2026-07-29T12:00:00Z',
      'userId': '11111111-1111-1111-1111-111111111101',
      'role': 'Student',
      'displayName': 'Dev Student One',
    });

    expect(tokens.accessToken, 'access');
    expect(tokens.role, 'Student');
  });

  test('CurrentUser parses housing assignment', () {
    final user = CurrentUser.fromJson({
      'id': '22222222-2222-2222-2222-222222222201',
      'universityUserId': 'stu001',
      'email': 'dev.student1@example.edu',
      'displayName': 'Dev Student One',
      'role': 'Student',
      'isActive': true,
      'needsOnboarding': false,
      'isOnboardingComplete': true,
      'firstName': 'Dev',
      'lastName': 'Student',
      'classStanding': 'Freshman',
      'selfReportedHousing': null,
      'currentHousingAssignment': {
        'sectionId': '44444444-4444-4444-4444-444444444401',
        'sectionName': 'North A',
        'residenceHallName': 'North Residence Hall',
        'campus': 'Main Campus',
      },
      'currentStaffAssignment': null,
    });

    expect(user.currentHousingAssignment?.sectionName, 'North A');
    expect(user.needsOnboarding, isFalse);
    expect(user.isOnboardingComplete, isTrue);
    expect(user.isOwner, isFalse);
  });

  test('CurrentUser parses isOwner flag', () {
    final json = {
      'id': '22222222-2222-2222-2222-222222222299',
      'universityUserId': 'adm001',
      'email': 'owner@example.edu',
      'displayName': 'Owner',
      'role': 'HousingAdmin',
      'isActive': true,
    };

    expect(CurrentUser.fromJson(json).isOwner, isFalse);
    expect(CurrentUser.fromJson({...json, 'isOwner': true}).isOwner, isTrue);
  });
}
