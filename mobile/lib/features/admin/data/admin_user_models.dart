import 'package:findmyra_mobile/shared/models/auth_models.dart';

const adminAssignableRoles = ['Student', 'RA', 'RD'];

String adminRoleLabel(String role) => switch (role) {
      'HousingAdmin' => 'Housing administrator',
      'RD' => 'Resident director',
      'RA' => 'Resident assistant',
      'Student' => 'Student',
      _ => role,
    };

class AdminUserSummary {
  const AdminUserSummary({
    required this.id,
    required this.email,
    required this.displayName,
    required this.role,
    required this.isActive,
    this.isOwner = false,
    this.currentHousingAssignment,
    this.currentStaffAssignment,
  });

  final String id;
  final String email;
  final String displayName;
  final String role;
  final bool isActive;
  final bool isOwner;
  final HousingAssignmentSummary? currentHousingAssignment;
  final StaffAssignmentSummary? currentStaffAssignment;

  factory AdminUserSummary.fromJson(Map<String, dynamic> json) {
    return AdminUserSummary(
      id: json['id'] as String,
      email: json['email'] as String,
      displayName: json['displayName'] as String,
      role: json['role'] as String,
      isActive: json['isActive'] as bool? ?? true,
      isOwner: json['isOwner'] as bool? ?? false,
      currentHousingAssignment: json['currentHousingAssignment'] == null
          ? null
          : HousingAssignmentSummary.fromJson(
              json['currentHousingAssignment'] as Map<String, dynamic>),
      currentStaffAssignment: json['currentStaffAssignment'] == null
          ? null
          : StaffAssignmentSummary.fromJson(
              json['currentStaffAssignment'] as Map<String, dynamic>),
    );
  }

  String? get placementLabel {
    final housing = currentHousingAssignment;
    if (housing != null) {
      return '${housing.residenceHallName} • ${housing.sectionName}';
    }
    final staff = currentStaffAssignment;
    if (staff != null) {
      return staff.sectionName == null
          ? staff.residenceHallName
          : '${staff.residenceHallName} • ${staff.sectionName}';
    }
    return null;
  }
}

class AdminUserPage {
  const AdminUserPage({
    required this.items,
    required this.page,
    required this.pageSize,
    required this.totalCount,
  });

  final List<AdminUserSummary> items;
  final int page;
  final int pageSize;
  final int totalCount;

  bool get hasPrevious => page > 1;
  bool get hasNext => page * pageSize < totalCount;

  factory AdminUserPage.fromJson(Map<String, dynamic> json) {
    return AdminUserPage(
      items: (json['items'] as List<dynamic>? ?? const [])
          .map((item) =>
              AdminUserSummary.fromJson(item as Map<String, dynamic>))
          .toList(),
      page: json['page'] as int? ?? 1,
      pageSize: json['pageSize'] as int? ?? 20,
      totalCount: json['totalCount'] as int? ?? 0,
    );
  }
}

class AdminUserQuery {
  const AdminUserQuery({this.search = '', this.page = 1});

  final String search;
  final int page;

  @override
  bool operator ==(Object other) =>
      other is AdminUserQuery && other.search == search && other.page == page;

  @override
  int get hashCode => Object.hash(search, page);
}
