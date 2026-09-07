class DevUser {
  const DevUser({
    required this.id,
    required this.email,
    required this.displayName,
    required this.role,
    required this.description,
  });

  final String id;
  final String email;
  final String displayName;
  final String role;
  final String description;

  factory DevUser.fromJson(Map<String, dynamic> json) {
    return DevUser(
      id: json['id'] as String,
      email: json['email'] as String,
      displayName: json['displayName'] as String,
      role: json['role'] as String,
      description: json['description'] as String? ?? '',
    );
  }
}

class EmailCodeChallenge {
  const EmailCodeChallenge({
    required this.challengeId,
    required this.message,
    this.expiresAt,
  });

  final String challengeId;
  final String message;
  final DateTime? expiresAt;

  factory EmailCodeChallenge.fromJson(Map<String, dynamic> json) =>
      EmailCodeChallenge(
        challengeId: json['challengeId'] as String,
        message: json['message'] as String,
        expiresAt: json['expiresAt'] == null
            ? null
            : DateTime.parse(json['expiresAt'] as String),
      );
}

class AuthTokens {
  const AuthTokens({
    required this.accessToken,
    required this.refreshToken,
    required this.accessTokenExpiresAt,
    required this.userId,
    required this.role,
    required this.displayName,
  });

  final String accessToken;
  final String refreshToken;
  final DateTime accessTokenExpiresAt;
  final String userId;
  final String role;
  final String displayName;

  factory AuthTokens.fromJson(Map<String, dynamic> json) {
    return AuthTokens(
      accessToken: json['accessToken'] as String,
      refreshToken: json['refreshToken'] as String,
      accessTokenExpiresAt:
          DateTime.parse(json['accessTokenExpiresAt'] as String),
      userId: json['userId'] as String,
      role: json['role'] as String,
      displayName: json['displayName'] as String,
    );
  }
}

class CurrentUser {
  const CurrentUser({
    required this.id,
    required this.universityUserId,
    required this.email,
    required this.displayName,
    required this.role,
    required this.isActive,
    this.currentHousingAssignment,
    this.currentStaffAssignment,
  });

  final String id;
  final String universityUserId;
  final String email;
  final String displayName;
  final String role;
  final bool isActive;
  final HousingAssignmentSummary? currentHousingAssignment;
  final StaffAssignmentSummary? currentStaffAssignment;

  factory CurrentUser.fromJson(Map<String, dynamic> json) {
    return CurrentUser(
      id: json['id'] as String,
      universityUserId: json['universityUserId'] as String,
      email: json['email'] as String,
      displayName: json['displayName'] as String,
      role: json['role'] as String,
      isActive: json['isActive'] as bool,
      currentHousingAssignment: json['currentHousingAssignment'] == null
          ? null
          : HousingAssignmentSummary.fromJson(
              json['currentHousingAssignment'] as Map<String, dynamic>,
            ),
      currentStaffAssignment: json['currentStaffAssignment'] == null
          ? null
          : StaffAssignmentSummary.fromJson(
              json['currentStaffAssignment'] as Map<String, dynamic>,
            ),
    );
  }
}

class HousingAssignmentSummary {
  const HousingAssignmentSummary({
    required this.sectionId,
    required this.sectionName,
    required this.residenceHallName,
    required this.campus,
  });

  final String sectionId;
  final String sectionName;
  final String residenceHallName;
  final String campus;

  factory HousingAssignmentSummary.fromJson(Map<String, dynamic> json) {
    return HousingAssignmentSummary(
      sectionId: json['sectionId'] as String,
      sectionName: json['sectionName'] as String,
      residenceHallName: json['residenceHallName'] as String,
      campus: json['campus'] as String,
    );
  }
}

class StaffAssignmentSummary {
  const StaffAssignmentSummary({
    required this.residenceHallName,
    this.sectionName,
  });

  final String residenceHallName;
  final String? sectionName;

  factory StaffAssignmentSummary.fromJson(Map<String, dynamic> json) {
    return StaffAssignmentSummary(
      residenceHallName: json['residenceHallName'] as String,
      sectionName: json['sectionName'] as String?,
    );
  }
}
