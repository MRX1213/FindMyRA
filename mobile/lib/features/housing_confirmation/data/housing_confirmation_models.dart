class CandidateSection {
  const CandidateSection({
    required this.sectionId,
    required this.sectionName,
    required this.residenceHallId,
    required this.residenceHallName,
    this.floor,
  });

  final String sectionId;
  final String sectionName;
  final int? floor;
  final String residenceHallId;
  final String residenceHallName;

  factory CandidateSection.fromJson(Map<String, dynamic> json) {
    return CandidateSection(
      sectionId: json['sectionId'] as String,
      sectionName: json['sectionName'] as String,
      floor: (json['floor'] as num?)?.toInt(),
      residenceHallId: json['residenceHallId'] as String? ?? '',
      residenceHallName: json['residenceHallName'] as String? ?? '',
    );
  }

  String get label {
    final floorLabel = floor == null ? '' : ' • Floor $floor';
    final hall = residenceHallName.isEmpty ? '' : '$residenceHallName • ';
    return '$hall$sectionName$floorLabel';
  }
}

class PendingHousingConfirmation {
  const PendingHousingConfirmation({
    required this.userId,
    required this.displayName,
    required this.email,
    required this.updatedAt,
    required this.mappingStatus,
    required this.candidateSections,
    this.selfReportedHousing,
  });

  final String userId;
  final String displayName;
  final String email;
  final String? selfReportedHousing;

  /// Exact server value, echoed back as `expectedUpdatedAt` for concurrency.
  final String updatedAt;
  final String mappingStatus;
  final List<CandidateSection> candidateSections;

  bool get isAmbiguous => candidateSections.length > 1;
  bool get canConfirm => candidateSections.isNotEmpty;

  factory PendingHousingConfirmation.fromJson(Map<String, dynamic> json) {
    return PendingHousingConfirmation(
      userId: json['userId'] as String,
      displayName: json['displayName'] as String? ?? '',
      email: json['email'] as String? ?? '',
      selfReportedHousing: _housingText(json['selfReportedHousing']),
      updatedAt: json['updatedAt'] as String,
      mappingStatus: json['mappingStatus'] as String? ?? 'Unknown',
      candidateSections:
          (json['candidateSections'] as List<dynamic>? ?? const [])
              .map((item) =>
                  CandidateSection.fromJson(item as Map<String, dynamic>))
              .toList(),
    );
  }
}

String? _housingText(Object? value) {
  if (value == null) return null;
  if (value is String) return value;
  if (value is Map) {
    final parts = <String>[
      if (value['houseCode'] != null) '${value['houseCode']}',
      if (value['floorCode'] != null) 'Floor ${value['floorCode']}',
      if (value['roomCode'] != null) 'Room ${value['roomCode']}',
      if (value['bedLocationCode'] != null) 'Bed ${value['bedLocationCode']}',
    ];
    return parts.isEmpty ? null : parts.join(' • ');
  }
  return value.toString();
}
