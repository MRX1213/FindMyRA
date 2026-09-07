class StudentPlacementOption {
  const StudentPlacementOption({
    required this.sectionId,
    required this.sectionName,
    required this.residenceHallId,
    required this.residenceHallName,
    required this.campus,
    this.floor,
  });

  final String sectionId;
  final String sectionName;
  final String residenceHallId;
  final String residenceHallName;
  final String campus;
  final int? floor;

  factory StudentPlacementOption.fromJson(Map<String, dynamic> json) {
    return StudentPlacementOption(
      sectionId: json['sectionId'] as String,
      sectionName: json['sectionName'] as String,
      residenceHallId: json['residenceHallId'] as String,
      residenceHallName: json['residenceHallName'] as String,
      campus: json['campus'] as String,
      floor: json['floor'] as int?,
    );
  }

  String get label {
    final floorLabel = floor == null ? '' : ' • Floor $floor';
    return '$residenceHallName • $sectionName$floorLabel';
  }
}

class ProvisionedStudentAccount {
  const ProvisionedStudentAccount({
    required this.id,
    required this.email,
    required this.displayName,
    required this.sectionName,
    required this.residenceHallName,
  });

  final String id;
  final String email;
  final String displayName;
  final String sectionName;
  final String residenceHallName;

  factory ProvisionedStudentAccount.fromJson(Map<String, dynamic> json) {
    return ProvisionedStudentAccount(
      id: json['id'] as String,
      email: json['email'] as String,
      displayName: json['displayName'] as String,
      sectionName: json['sectionName'] as String,
      residenceHallName: json['residenceHallName'] as String,
    );
  }
}
