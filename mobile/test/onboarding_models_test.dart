import 'dart:convert';
import 'dart:io';

import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:findmyra_mobile/shared/models/housing_catalog_models.dart';
import 'package:flutter_test/flutter_test.dart';

Map<String, dynamic> _houseFromFixture(Map<String, dynamic> fixture) {
  final floors = fixture['floors'] as Map<String, dynamic>;
  final code = fixture['code'] as String;
  final useLaLabels = code == 'livingston-alexander';
  final prefix = switch (code) {
    'fesermayer' => 'FE',
    'dorn' => 'DN',
    'livingston-alexander' => 'LA',
    _ => code,
  };
  return {
    'code': code,
    'name': fixture['building'],
    'classStanding': fixture['classStanding'],
    'floors': floors.entries.map((floorEntry) {
      final rooms = floorEntry.value as Map<String, dynamic>;
      return {
        'code': floorEntry.key,
        'name': 'Floor ${floorEntry.key}',
        'rooms': rooms.entries.map((roomEntry) {
          final spaces = (roomEntry.value as List<dynamic>).cast<String>();
          return {
            'code': roomEntry.key,
            'name': roomEntry.key,
            'bedLocations': spaces
                .map((space) => {
                      'code': space,
                      'name': useLaLabels
                          ? 'LA${roomEntry.key}$space'
                          : '$prefix-${roomEntry.key}$space',
                    })
                .toList(),
          };
        }).toList(),
      };
    }).toList(),
    'rooms': <dynamic>[],
  };
}

Map<String, dynamic> _floorlessHouse({
  required String code,
  required String name,
  required Map<String, List<String>> units,
}) {
  return {
    'code': code,
    'name': name,
    'classStanding': 'Upperclassman',
    'floors': <dynamic>[],
    'rooms': units.entries
        .map((entry) => {
              'code': entry.key,
              'name': 'Unit ${entry.key}',
              'bedLocations': entry.value
                  .map((space) => {
                        'code': space,
                        'name':
                            '${code.substring(0, 2).toUpperCase()}-${entry.key}-$space',
                      })
                  .toList(),
            })
        .toList(),
  };
}

HousingCatalog _sampleCatalog() {
  return HousingCatalog.fromJson({
    'isAvailable': true,
    'status': 'Available',
    'message': 'Select your residence, room, and space.',
    'houses': [
      _houseFromFixture(_loadFezermayerFixture()),
      _houseFromFixture(_loadLivingstonAlexanderFixture()),
      _houseFromFixture(_loadDornFixture()),
      _floorlessHouse(
        code: 'baldwin',
        name: 'Baldwin',
        units: {
          '01': ['2A', '3A', '3B'],
        },
      ),
      _floorlessHouse(
        code: 'cather',
        name: 'Cather',
        units: {
          '01': ['2A', '3A'],
        },
      ),
    ],
  });
}

Map<String, dynamic> _loadDornFixture() {
  final file = File('test/fixtures/dorn_catalog_verified.json');
  return jsonDecode(file.readAsStringSync()) as Map<String, dynamic>;
}

Map<String, dynamic> _loadFezermayerFixture() {
  final file = File('test/fixtures/fezermayer_catalog_verified.json');
  return jsonDecode(file.readAsStringSync()) as Map<String, dynamic>;
}

Map<String, dynamic> _loadLivingstonAlexanderFixture() {
  final file =
      File('test/fixtures/livingston_alexander_catalog_verified.json');
  return jsonDecode(file.readAsStringSync()) as Map<String, dynamic>;
}

void main() {
  test('CurrentUser parses onboarding state for a new student', () {
    final user = CurrentUser.fromJson({
      'id': 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeee0002',
      'universityUserId': 'pending:new.student@example.edu',
      'email': 'new.student@example.edu',
      'displayName': 'new.student',
      'role': 'Student',
      'isActive': true,
      'needsOnboarding': true,
      'isOnboardingComplete': false,
      'firstName': null,
      'lastName': null,
      'classStanding': null,
      'selfReportedHousing': null,
      'currentHousingAssignment': null,
      'currentStaffAssignment': null,
    });

    expect(user.needsOnboarding, isTrue);
    expect(user.isOnboardingComplete, isFalse);
    expect(user.firstName, isNull);
  });

  test(
      'HousingCatalog parses exact Fesermayer multi-floor inventory from verified fixture',
      () {
    final fixture = _loadFezermayerFixture();
    final catalog = _sampleCatalog();
    final fezermayer =
        catalog.houses.firstWhere((h) => h.code == 'fesermayer');
    final expectedFloors = fixture['floors'] as Map<String, dynamic>;

    expect(fezermayer.name, 'Fesermayer');
    expect(fezermayer.classStanding, 'Freshman');
    expect(fezermayer.rooms, isEmpty);
    expect(fezermayer.floors.map((f) => f.code), ['1', '2', '3']);
    expect(fezermayer.requiresFloorSelection, isTrue);
    expect(fezermayer.isFloorless, isFalse);

    var totalRooms = 0;
    var totalSpaces = 0;
    for (final floorEntry in expectedFloors.entries) {
      final floor =
          fezermayer.floors.firstWhere((f) => f.code == floorEntry.key);
      final expectedRooms = floorEntry.value as Map<String, dynamic>;
      expect(floor.rooms.map((r) => r.code), expectedRooms.keys);
      for (final roomEntry in expectedRooms.entries) {
        final room = floor.rooms.firstWhere((r) => r.code == roomEntry.key);
        final spaces = (roomEntry.value as List<dynamic>).cast<String>();
        expect(room.bedLocations.map((b) => b.code), spaces);
        totalRooms++;
        totalSpaces += spaces.length;
      }
    }

    expect(totalRooms, fixture['roomCount']);
    expect(totalSpaces, fixture['spaceCount']);
    expect(totalRooms, 36);
    expect(totalSpaces, 144);

    final room309 = fezermayer.floors
        .firstWhere((f) => f.code == '3')
        .rooms
        .firstWhere((r) => r.code == '309');
    expect(
      room309.bedLocations.map((b) => b.code),
      ['C-A', 'C-B', 'D-A', 'D-B'],
    );

    final room310 = fezermayer.floors
        .firstWhere((f) => f.code == '3')
        .rooms
        .firstWhere((r) => r.code == '310');
    expect(
      room310.bedLocations.map((b) => b.code),
      ['C-A', 'C-B', 'D-A', 'H-A', 'H-B'],
    );

    final provenance = fixture['provenance'] as Map<String, dynamic>;
    expect(provenance['priorScreenshotSpaceCount'], 124);
    expect(provenance['correctedSpaceCount'], 144);
  });

  test('HousingCatalog parses exact Dorn multi-floor inventory from verified fixture',
      () {
    final fixture = _loadDornFixture();
    final catalog = _sampleCatalog();
    final dorn = catalog.houses.firstWhere((h) => h.code == 'dorn');
    final expectedFloors = fixture['floors'] as Map<String, dynamic>;

    expect(dorn.name, 'Dorn');
    expect(dorn.classStanding, 'Upperclassman');
    expect(dorn.rooms, isEmpty);
    expect(dorn.floors.map((f) => f.code), ['1', '2', '3']);

    var totalRooms = 0;
    var totalSpaces = 0;
    for (final floorEntry in expectedFloors.entries) {
      final floor = dorn.floors.firstWhere((f) => f.code == floorEntry.key);
      final expectedRooms = floorEntry.value as Map<String, dynamic>;
      expect(floor.rooms.map((r) => r.code), expectedRooms.keys);
      for (final roomEntry in expectedRooms.entries) {
        final room = floor.rooms.firstWhere((r) => r.code == roomEntry.key);
        final spaces = (roomEntry.value as List<dynamic>).cast<String>();
        expect(room.bedLocations.map((b) => b.code), spaces);
        totalRooms++;
        totalSpaces += spaces.length;
      }
    }

    expect(totalRooms, fixture['roomCount']);
    expect(totalSpaces, fixture['spaceCount']);
    expect(totalRooms, 25);
    expect(totalSpaces, 93);
  });

  test(
      'HousingCatalog parses exact Livingston Alexander inventory with LA labels',
      () {
    final fixture = _loadLivingstonAlexanderFixture();
    final catalog = _sampleCatalog();
    final la =
        catalog.houses.firstWhere((h) => h.code == 'livingston-alexander');
    final expectedFloors = fixture['floors'] as Map<String, dynamic>;

    expect(la.name, 'Livingston Alexander');
    expect(la.classStanding, 'Freshman');
    expect(la.rooms, isEmpty);
    expect(la.floors.map((f) => f.code), ['1', '2', '3']);
    expect(la.requiresFloorSelection, isTrue);

    var totalRooms = 0;
    var totalSpaces = 0;
    for (final floorEntry in expectedFloors.entries) {
      final floor = la.floors.firstWhere((f) => f.code == floorEntry.key);
      final expectedRooms = floorEntry.value as Map<String, dynamic>;
      expect(floor.rooms.map((r) => r.code), expectedRooms.keys);
      for (final roomEntry in expectedRooms.entries) {
        final room = floor.rooms.firstWhere((r) => r.code == roomEntry.key);
        final spaces = (roomEntry.value as List<dynamic>).cast<String>();
        expect(room.bedLocations.map((b) => b.code), spaces);
        for (final space in spaces) {
          expect(
            room.bedLocations.firstWhere((b) => b.code == space).name,
            'LA${room.code}$space',
          );
        }
        totalRooms++;
        totalSpaces += spaces.length;
      }
    }

    expect(totalRooms, fixture['roomCount']);
    expect(totalSpaces, fixture['spaceCount']);
    expect(totalRooms, 91);
    expect(totalSpaces, 176);

    final room114 = la.floors
        .firstWhere((f) => f.code == '1')
        .rooms
        .firstWhere((r) => r.code == '114');
    expect(room114.bedLocations.map((b) => b.code), ['A']);
    expect(room114.bedLocations.any((b) => b.code == 'B'), isFalse);

    final room154 = la.floors
        .firstWhere((f) => f.code == '1')
        .rooms
        .firstWhere((r) => r.code == '154');
    expect(room154.bedLocations.map((b) => b.code), ['A', 'B']);

    final provenance = fixture['provenance'] as Map<String, dynamic>;
    expect(provenance['identifierAdditions'], contains('LA-154-A'));
    expect(provenance['identifierRemovals'], contains('LA-114-B'));
  });

  test('HousingCatalog floorless houses expose rooms without floor sentinel', () {
    final catalog = _sampleCatalog();
    final baldwin = catalog.houses.firstWhere((h) => h.code == 'baldwin');
    final cather = catalog.houses.firstWhere((h) => h.code == 'cather');

    expect(baldwin.requiresFloorSelection, isFalse);
    expect(baldwin.isFloorless, isTrue);
    expect(baldwin.floors, isEmpty);
    expect(baldwin.rooms, isNotEmpty);
    expect(baldwin.selectableRooms.map((r) => r.code), contains('01'));
    expect(baldwin.rooms.first.name, 'Unit 01');
    expect(
      baldwin.rooms.any((r) =>
          r.code == 'unspecified' ||
          r.name.contains('Floor not specified')),
      isFalse,
    );

    expect(cather.isFloorless, isTrue);
    expect(cather.floors, isEmpty);
  });

  test('HousingCatalog filters houses by class standing', () {
    final catalog = _sampleCatalog();

    final freshman = catalog.housesFor('Freshman');
    expect(freshman.map((h) => h.code).toSet(),
        {'fesermayer', 'livingston-alexander'});
    expect(freshman.map((h) => h.name).toSet(),
        {'Fesermayer', 'Livingston Alexander'});

    final upper = catalog.housesFor('Upperclassman');
    expect(upper.map((h) => h.code).toSet(),
        {'dorn', 'baldwin', 'cather'});
    expect(catalog.housesFor(null), isEmpty);
  });

  test(
      'HousingSelection cascade reset works across floored and floorless houses',
      () {
    final catalog = _sampleCatalog();
    final freshman = catalog.housesFor('Freshman');
    final fezermayer = freshman.firstWhere((h) => h.code == 'fesermayer');
    final la =
        freshman.firstWhere((h) => h.code == 'livingston-alexander');
    final dorn = catalog.houses.firstWhere((h) => h.code == 'dorn');
    final baldwin = catalog.houses.firstWhere((h) => h.code == 'baldwin');

    final room203 = fezermayer.floors
        .firstWhere((f) => f.code == '2')
        .rooms
        .firstWhere((r) => r.code == '203');
    expect(room203.bedLocations.map((b) => b.code), contains('H-A'));
    expect(room203.bedLocations.map((b) => b.code), contains('D-A'));

    var selection = const HousingSelection(
      houseCode: 'fesermayer',
      floorCode: '2',
      roomCode: '203',
      bedLocationCode: 'H-A',
    );

    selection = selection.copyWithClassStandingReset();
    expect(selection.houseCode, isNull);
    expect(selection.floorCode, isNull);

    selection = const HousingSelection(
      houseCode: 'fesermayer',
      floorCode: '3',
      roomCode: '309',
      bedLocationCode: 'D-A',
    ).copyWithHouse('livingston-alexander');
    expect(selection.houseCode, 'livingston-alexander');
    expect(selection.floorCode, isNull);
    expect(selection.roomCode, isNull);

    selection = const HousingSelection(
      houseCode: 'fesermayer',
      floorCode: '3',
      roomCode: '309',
      bedLocationCode: 'D-A',
    ).copyWithHouse('baldwin');
    expect(selection.houseCode, 'baldwin');
    expect(selection.floorCode, isNull);
    expect(selection.roomCode, isNull);

    selection = selection.copyWithFloorlessRoom('01');
    expect(selection.houseCode, 'baldwin');
    expect(selection.floorCode, isNull);
    expect(selection.roomCode, '01');
    expect(selection.bedLocationCode, isNull);
    expect(selection.toJson()['floorCode'], isNull);

    selection = selection.copyWithBedLocation('3A');
    expect(selection.floorCode, isNull);
    expect(selection.bedLocationCode, '3A');

    // Switching floorless -> floored clears unit/space.
    selection = selection.copyWithHouse('dorn');
    expect(selection.floorCode, isNull);
    expect(selection.roomCode, isNull);
    expect(selection.bedLocationCode, isNull);
    expect(dorn.requiresFloorSelection, isTrue);
    expect(baldwin.requiresFloorSelection, isFalse);

    expect(
      fezermayer.floors
          .firstWhere((f) => f.code == '2')
          .rooms
          .any((r) => r.code == '309'),
      isFalse,
    );
    expect(
      la.floors.firstWhere((f) => f.code == '2').rooms.any((r) => r.code == '121'),
      isFalse,
    );
  });
}
