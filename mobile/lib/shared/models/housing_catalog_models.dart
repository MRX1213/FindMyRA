class HousingCatalog {
  const HousingCatalog({
    required this.isAvailable,
    required this.status,
    required this.message,
    required this.houses,
  });

  final bool isAvailable;
  final String status;
  final String message;
  final List<HousingCatalogHouse> houses;

  factory HousingCatalog.fromJson(Map<String, dynamic> json) => HousingCatalog(
        isAvailable: json['isAvailable'] as bool? ?? false,
        status: json['status'] as String? ?? 'Pending',
        message: json['message'] as String? ?? '',
        houses: (json['houses'] as List<dynamic>? ?? [])
            .map((item) =>
                HousingCatalogHouse.fromJson(item as Map<String, dynamic>))
            .toList(),
      );

  List<HousingCatalogHouse> housesFor(String? classStanding) {
    if (classStanding == null || classStanding.isEmpty) {
      return const [];
    }
    return houses
        .where((house) =>
            house.classStanding.toLowerCase() == classStanding.toLowerCase())
        .toList();
  }
}

class HousingCatalogHouse {
  const HousingCatalogHouse({
    required this.code,
    required this.name,
    required this.classStanding,
    required this.floors,
    required this.rooms,
  });

  final String code;
  final String name;
  final String classStanding;
  final List<HousingCatalogFloor> floors;
  final List<HousingCatalogRoom> rooms;

  /// Floor dropdown is shown only when the catalog publishes floors.
  /// Floorless houses (BA/CA/FA/FI/HE/EL/ME/ST) expose rooms on [rooms] with empty [floors].
  bool get requiresFloorSelection => floors.isNotEmpty;

  bool get isFloorless => floors.isEmpty && rooms.isNotEmpty;

  List<HousingCatalogRoom> get selectableRooms {
    if (rooms.isNotEmpty) {
      return rooms;
    }
    return floors.expand((floor) => floor.rooms).toList();
  }

  factory HousingCatalogHouse.fromJson(Map<String, dynamic> json) =>
      HousingCatalogHouse(
        code: json['code'] as String,
        name: json['name'] as String,
        classStanding: json['classStanding'] as String? ?? '',
        floors: (json['floors'] as List<dynamic>? ?? [])
            .map((item) =>
                HousingCatalogFloor.fromJson(item as Map<String, dynamic>))
            .toList(),
        rooms: (json['rooms'] as List<dynamic>? ?? [])
            .map((item) =>
                HousingCatalogRoom.fromJson(item as Map<String, dynamic>))
            .toList(),
      );
}

class HousingCatalogFloor {
  const HousingCatalogFloor({
    required this.code,
    required this.name,
    required this.rooms,
  });

  final String code;
  final String name;
  final List<HousingCatalogRoom> rooms;

  factory HousingCatalogFloor.fromJson(Map<String, dynamic> json) =>
      HousingCatalogFloor(
        code: json['code'] as String,
        name: json['name'] as String,
        rooms: (json['rooms'] as List<dynamic>? ?? [])
            .map((item) =>
                HousingCatalogRoom.fromJson(item as Map<String, dynamic>))
            .toList(),
      );
}

class HousingCatalogRoom {
  const HousingCatalogRoom({
    required this.code,
    required this.name,
    required this.bedLocations,
  });

  final String code;
  final String name;
  final List<HousingCatalogBedLocation> bedLocations;

  factory HousingCatalogRoom.fromJson(Map<String, dynamic> json) =>
      HousingCatalogRoom(
        code: json['code'] as String,
        name: json['name'] as String,
        bedLocations: (json['bedLocations'] as List<dynamic>? ?? [])
            .map((item) => HousingCatalogBedLocation.fromJson(
                item as Map<String, dynamic>))
            .toList(),
      );
}

class HousingCatalogBedLocation {
  const HousingCatalogBedLocation({
    required this.code,
    required this.name,
  });

  final String code;
  final String name;

  factory HousingCatalogBedLocation.fromJson(Map<String, dynamic> json) =>
      HousingCatalogBedLocation(
        code: json['code'] as String,
        name: json['name'] as String,
      );
}

/// Cascading self-reported housing selection with dependent reset semantics.
class HousingSelection {
  const HousingSelection({
    this.houseCode,
    this.floorCode,
    this.roomCode,
    this.bedLocationCode,
  });

  final String? houseCode;
  final String? floorCode;
  final String? roomCode;
  final String? bedLocationCode;

  bool get hasAny =>
      houseCode != null ||
      floorCode != null ||
      roomCode != null ||
      bedLocationCode != null;

  /// Changing status clears building, room, and space.
  HousingSelection copyWithClassStandingReset() => const HousingSelection();

  HousingSelection copyWithHouse(String? code) => HousingSelection(
        houseCode: code,
      );

  HousingSelection copyWithFloor(String? code) => HousingSelection(
        houseCode: houseCode,
        floorCode: code,
      );

  HousingSelection copyWithRoom(String? code) => HousingSelection(
        houseCode: houseCode,
        floorCode: floorCode,
        roomCode: code,
      );

  /// Room selection for floorless houses — floor stays absent (null), never a sentinel.
  HousingSelection copyWithFloorlessRoom(String? code) => HousingSelection(
        houseCode: houseCode,
        roomCode: code,
      );

  HousingSelection copyWithBedLocation(String? code) => HousingSelection(
        houseCode: houseCode,
        floorCode: floorCode,
        roomCode: roomCode,
        bedLocationCode: code,
      );

  Map<String, dynamic> toJson() => {
        'houseCode': houseCode,
        'floorCode': floorCode,
        'roomCode': roomCode,
        'bedLocationCode': bedLocationCode,
      };
}
