import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/shared/models/housing_catalog_models.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';

class HousingCascadeFields extends StatelessWidget {
  const HousingCascadeFields({
    super.key,
    required this.catalog,
    required this.classStanding,
    required this.selection,
    required this.onChanged,
  });

  final HousingCatalog catalog;
  final String? classStanding;
  final HousingSelection selection;
  final ValueChanged<HousingSelection> onChanged;

  @override
  Widget build(BuildContext context) {
    if (!catalog.isAvailable || catalog.houses.isEmpty) {
      return PittInfoBanner(
        icon: Icons.apartment_outlined,
        title: 'Housing catalog pending',
        body: catalog.message.isEmpty
            ? 'Residence, room, and space choices will appear here once the official catalog is published.'
            : catalog.message,
      );
    }

    if (classStanding == null) {
      return const PittInfoBanner(
        icon: Icons.apartment_outlined,
        title: 'Choose your status first',
        body:
            'Building options depend on whether you are a Freshman or Upperclassman.',
      );
    }

    final houses = catalog.housesFor(classStanding);
    if (houses.isEmpty) {
      return const PittInfoBanner(
        icon: Icons.apartment_outlined,
        title: 'No residences for this status',
        body: 'There are no published buildings for the selected status yet.',
      );
    }

    final house = _houseFor(houses, selection.houseCode);
    final requiresFloor = house?.requiresFloorSelection ?? false;
    final floor = requiresFloor ? _floorFor(house, selection.floorCode) : null;
    final rooms = requiresFloor
        ? (floor?.rooms ?? const <HousingCatalogRoom>[])
        : (house?.rooms ?? const <HousingCatalogRoom>[]);
    final room = _roomFor(rooms, selection.roomCode);
    final roomEnabled =
        house != null && (!requiresFloor || floor != null);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        KeyedSubtree(
          key: ValueKey(
              'house-field-${classStanding ?? 'none'}-${selection.houseCode}'),
          child: DropdownButtonFormField<String>(
            key: const Key('onboarding-house-dropdown'),
            initialValue: selection.houseCode,
            hint: const Text('Select residence'),
            decoration: const InputDecoration(labelText: 'Residence'),
            items: houses
                .map((item) => DropdownMenuItem(
                      value: item.code,
                      child: Text(item.name),
                    ))
                .toList(),
            onChanged: (value) => onChanged(selection.copyWithHouse(value)),
          ),
        ),
        if (requiresFloor) ...[
          const SizedBox(height: 12),
          KeyedSubtree(
            key: ValueKey(
                'floor-field-${selection.houseCode}-${selection.floorCode}'),
            child: DropdownButtonFormField<String>(
              key: const Key('onboarding-floor-dropdown'),
              initialValue: selection.floorCode,
              hint: const Text('Select floor'),
              decoration: const InputDecoration(labelText: 'Floor'),
              items: (house?.floors ?? [])
                  .map((item) => DropdownMenuItem(
                        value: item.code,
                        child: Text(item.name),
                      ))
                  .toList(),
              onChanged: house == null
                  ? null
                  : (value) => onChanged(selection.copyWithFloor(value)),
            ),
          ),
        ],
        const SizedBox(height: 12),
        KeyedSubtree(
          key: ValueKey(
              'room-field-${selection.houseCode}-${selection.floorCode}-${selection.roomCode}'),
          child: DropdownButtonFormField<String>(
            key: const Key('onboarding-room-dropdown'),
            initialValue: selection.roomCode,
            hint: Text(house == null || requiresFloor
                ? 'Select room'
                : 'Select room / unit'),
            decoration: InputDecoration(
              labelText: house == null || requiresFloor
                  ? 'Room / suite'
                  : 'Room / unit',
            ),
            items: rooms
                .map((item) => DropdownMenuItem(
                      value: item.code,
                      child: Text(item.name),
                    ))
                .toList(),
            onChanged: !roomEnabled
                ? null
                : (value) => onChanged(
                      requiresFloor
                          ? selection.copyWithRoom(value)
                          : selection.copyWithFloorlessRoom(value),
                    ),
          ),
        ),
        const SizedBox(height: 12),
        KeyedSubtree(
          key: ValueKey(
              'bed-field-${selection.roomCode}-${selection.bedLocationCode}'),
          child: DropdownButtonFormField<String>(
            key: const Key('onboarding-bed-dropdown'),
            initialValue: selection.bedLocationCode,
            hint: const Text('Select space'),
            decoration: const InputDecoration(labelText: 'Space'),
            items: (room?.bedLocations ?? [])
                .map((item) => DropdownMenuItem(
                      value: item.code,
                      child: Text(item.name),
                    ))
                .toList(),
            onChanged: room == null
                ? null
                : (value) => onChanged(selection.copyWithBedLocation(value)),
          ),
        ),
        const SizedBox(height: 8),
        Text(
          'Self-reported housing is for your profile only. Trusted RA coverage still comes from official placements.',
          style: Theme.of(context).textTheme.bodySmall?.copyWith(
                color: PittColors.navy.withValues(alpha: 0.72),
              ),
        ),
      ],
    );
  }

  HousingCatalogHouse? _houseFor(
      List<HousingCatalogHouse> houses, String? code) {
    if (code == null) return null;
    for (final house in houses) {
      if (house.code == code) return house;
    }
    return null;
  }

  HousingCatalogFloor? _floorFor(HousingCatalogHouse? house, String? code) {
    if (house == null || code == null) return null;
    for (final floor in house.floors) {
      if (floor.code == code) return floor;
    }
    return null;
  }

  HousingCatalogRoom? _roomFor(
      List<HousingCatalogRoom> rooms, String? code) {
    if (code == null) return null;
    for (final room in rooms) {
      if (room.code == code) return room;
    }
    return null;
  }
}
