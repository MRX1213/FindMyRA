import 'dart:convert';
import 'dart:io';

import 'package:findmyra_mobile/features/onboarding/presentation/student_onboarding_screen.dart';
import 'package:findmyra_mobile/shared/models/housing_catalog_models.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

Map<String, dynamic> _houseFromFixture(Map<String, dynamic> fixture) {
  final floors = fixture['floors'] as Map<String, dynamic>;
  final code = fixture['code'] as String;
  final useLaLabels = code == 'livingston-alexander';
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
                          : '${roomEntry.key} $space',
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
  required String prefix,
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
                        'name': '$prefix-${entry.key}-$space',
                      })
                  .toList(),
            })
        .toList(),
  };
}

HousingCatalog _availableCatalog() {
  final fezermayer = jsonDecode(
          File('test/fixtures/fezermayer_catalog_verified.json')
              .readAsStringSync())
      as Map<String, dynamic>;
  final livingston = jsonDecode(
          File('test/fixtures/livingston_alexander_catalog_verified.json')
              .readAsStringSync())
      as Map<String, dynamic>;
  final dorn = jsonDecode(
          File('test/fixtures/dorn_catalog_verified.json').readAsStringSync())
      as Map<String, dynamic>;
  return HousingCatalog.fromJson({
    'isAvailable': true,
    'status': 'Available',
    'message': 'Select your residence, room, and space.',
    'houses': [
      _houseFromFixture(fezermayer),
      _houseFromFixture(livingston),
      _houseFromFixture(dorn),
      _floorlessHouse(
        code: 'baldwin',
        name: 'Baldwin',
        prefix: 'BA',
        units: {
          '01': ['2A', '3A', '3B'],
        },
      ),
      _floorlessHouse(
        code: 'cather',
        name: 'Cather',
        prefix: 'CA',
        units: {
          '01': ['2A', '3A'],
        },
      ),
    ],
  });
}

DropdownButtonFormField<String> _dropdown(WidgetTester tester, Finder finder) =>
    tester.widget<DropdownButtonFormField<String>>(finder);

void main() {
  testWidgets(
      'onboarding requires explicit picks among Fesermayer and Livingston Alexander, Dorn cascade, and resets',
      (tester) async {
    Map<String, dynamic>? savedPayload;

    await tester.pumpWidget(MaterialApp(
      home: StudentOnboardingScreen(
        catalog: _availableCatalog(),
        onSave: (payload) async {
          savedPayload = payload;
        },
      ),
    ));

    expect(find.text('What is your status?'), findsOneWidget);
    expect(find.text('Select status'), findsOneWidget);
    expect(find.byKey(const Key('onboarding-floor-dropdown')), findsNothing);
    expect(find.text('Fesermayer'), findsNothing);
    expect(find.text('Livingston Alexander'), findsNothing);
    expect(find.text('Dorn'), findsNothing);

    await tester.enterText(
        find.byKey(const Key('onboarding-first-name')), 'Ada');
    await tester.enterText(
        find.byKey(const Key('onboarding-last-name')), 'Lovelace');

    await tester.tap(find.byKey(const Key('onboarding-class-standing')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Freshman').last);
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('onboarding-house-dropdown')), findsOneWidget);
    expect(find.byKey(const Key('onboarding-floor-dropdown')), findsNothing);
    expect(find.text('Select residence'), findsOneWidget);
    expect(find.text('Select room'), findsOneWidget);
    expect(find.text('Select space'), findsOneWidget);

    expect(
        _dropdown(tester, find.byKey(const Key('onboarding-house-dropdown')))
            .initialValue,
        isNull);
    expect(
      _dropdown(tester, find.byKey(const Key('onboarding-room-dropdown')))
          .onChanged,
      isNull,
    );
    expect(
      _dropdown(tester, find.byKey(const Key('onboarding-bed-dropdown')))
          .onChanged,
      isNull,
    );

    await tester.tap(find.byKey(const Key('onboarding-house-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('Fesermayer'), findsWidgets);
    expect(find.text('Livingston Alexander'), findsWidgets);
    expect(find.text('Dorn'), findsNothing);
    await tester.tap(find.text('Livingston Alexander').last);
    await tester.pumpAndSettle();

    expect(find.text('Livingston Alexander'), findsWidgets);
    expect(find.byKey(const Key('onboarding-floor-dropdown')), findsOneWidget);
    expect(find.text('Select floor'), findsOneWidget);
    expect(
      _dropdown(tester, find.byKey(const Key('onboarding-floor-dropdown')))
          .initialValue,
      isNull,
    );
    expect(
      _dropdown(tester, find.byKey(const Key('onboarding-room-dropdown')))
          .onChanged,
      isNull,
    );

    await tester.ensureVisible(find.byKey(const Key('onboarding-floor-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-floor-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('Floor 1'), findsWidgets);
    expect(find.text('Floor 2'), findsWidgets);
    expect(find.text('Floor 3'), findsWidgets);
    await tester.tap(find.text('Floor 1').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('121'), findsWidgets);
    expect(find.text('114'), findsWidgets);
    expect(find.text('150'), findsNothing);
    await tester.tap(find.text('121').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('LA121A'), findsWidgets);
    expect(find.text('LA121B'), findsWidgets);
    await tester.tap(find.text('LA121A').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-house-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-house-dropdown')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Fesermayer').last);
    await tester.pumpAndSettle();
    expect(find.text('LA121A'), findsNothing);
    expect(find.text('Select floor'), findsOneWidget);
    expect(
      _dropdown(tester, find.byKey(const Key('onboarding-floor-dropdown')))
          .initialValue,
      isNull,
    );

    await tester.ensureVisible(find.byKey(const Key('onboarding-floor-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-floor-dropdown')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Floor 2').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('203'), findsWidgets);
    expect(find.text('209'), findsWidgets);
    expect(find.text('309'), findsNothing);
    await tester.tap(find.text('203').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('203 H-A'), findsWidgets);
    expect(find.text('203 D-A'), findsWidgets);
    await tester.tap(find.text('203 H-A').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-floor-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-floor-dropdown')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Floor 3').last);
    await tester.pumpAndSettle();
    expect(find.text('203 H-A'), findsNothing);
    expect(find.text('Select room'), findsOneWidget);

    await tester.ensureVisible(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('309'), findsWidgets);
    expect(find.text('310'), findsWidgets);
    expect(find.text('203'), findsNothing);
    await tester.tap(find.text('309').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('309 D-A'), findsWidgets);
    expect(find.text('309 D-B'), findsWidgets);
    expect(find.text('309 D'), findsNothing);
    await tester.tap(find.text('309 D-A').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-class-standing')));
    await tester.tap(find.byKey(const Key('onboarding-class-standing')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Upperclassman').last);
    await tester.pumpAndSettle();

    expect(find.text('309 D-A'), findsNothing);
    expect(find.text('Select residence'), findsOneWidget);
    expect(find.byKey(const Key('onboarding-floor-dropdown')), findsNothing);

    await tester.ensureVisible(find.byKey(const Key('onboarding-house-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-house-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('Dorn'), findsWidgets);
    expect(find.text('Baldwin'), findsWidgets);
    expect(find.text('Cather'), findsWidgets);
    expect(find.text('Fesermayer'), findsNothing);
    await tester.tap(find.text('Dorn').last);
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('onboarding-floor-dropdown')), findsOneWidget);
    await tester.ensureVisible(find.byKey(const Key('onboarding-floor-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-floor-dropdown')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Floor 2').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('209'), findsWidgets);
    expect(find.text('108'), findsNothing);
    await tester.tap(find.text('209').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('209 H-A').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-floor-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-floor-dropdown')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Floor 1').last);
    await tester.pumpAndSettle();
    expect(find.text('209 H-A'), findsNothing);

    await tester.ensureVisible(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('108'), findsWidgets);
    expect(find.text('209'), findsNothing);
    await tester.tap(find.text('108').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('108 C-A'), findsWidgets);
    expect(find.text('108 C-B'), findsNothing);
    await tester.tap(find.text('108 D-A').last);
    await tester.pumpAndSettle();

    // Switch floored Dorn -> floorless Cather: no floor dropdown, null floor persisted.
    await tester.ensureVisible(find.byKey(const Key('onboarding-house-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-house-dropdown')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Cather').last);
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('onboarding-floor-dropdown')), findsNothing);
    expect(find.text('Floor not specified'), findsNothing);
    expect(find.text('Select room / unit'), findsOneWidget);
    expect(
      _dropdown(tester, find.byKey(const Key('onboarding-room-dropdown')))
          .onChanged,
      isNotNull,
    );

    await tester.ensureVisible(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('Unit 01'), findsWidgets);
    await tester.tap(find.text('Unit 01').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.pumpAndSettle();
    expect(find.text('CA-01-2A'), findsWidgets);
    await tester.tap(find.text('CA-01-2A').last);
    await tester.pumpAndSettle();

    // Switch floorless -> floored restores floor dropdown and clears cascade.
    await tester.ensureVisible(find.byKey(const Key('onboarding-house-dropdown')));
    await tester.tap(find.byKey(const Key('onboarding-house-dropdown')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Baldwin').last);
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('onboarding-floor-dropdown')), findsNothing);
    expect(find.text('CA-01-2A'), findsNothing);
    expect(find.text('Select room / unit'), findsOneWidget);

    await tester.tap(find.byKey(const Key('onboarding-room-dropdown')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Unit 01').last);
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('onboarding-bed-dropdown')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('BA-01-3A').last);
    await tester.pumpAndSettle();

    await tester.ensureVisible(find.text('Finish setup'));
    await tester.tap(find.text('Finish setup'));
    await tester.pumpAndSettle();

    expect(savedPayload, isNotNull);
    expect(savedPayload!['firstName'], 'Ada');
    expect(savedPayload!['lastName'], 'Lovelace');
    expect(savedPayload!['classStanding'], 'Upperclassman');
    expect(savedPayload!['complete'], isTrue);
    expect(savedPayload!['housing'], isA<Map>());
    final housing = savedPayload!['housing'] as Map;
    expect(housing['houseCode'], 'baldwin');
    expect(housing['floorCode'], isNull);
    expect(housing['roomCode'], '01');
    expect(housing['bedLocationCode'], '3A');
  });
}
