import 'package:findmyra_mobile/features/requests/data/request_models.dart';
import 'package:findmyra_mobile/features/requests/presentation/request_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets(
    'LA supply form hides toilet paper when server catalog omits it',
    (tester) async {
      tester.view.physicalSize = const Size(800, 1600);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.resetPhysicalSize);
      addTearDown(tester.view.resetDevicePixelRatio);

      SupplyRequestDraft? submitted;
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: SupplyRequestForm(
              items: const [
                SupplyItem(
                  id: '55555555-5555-5555-5555-555555555502',
                  name: 'Small Trash Bags',
                  description: 'Bathroom liners',
                  maximumQuantity: 2,
                ),
                SupplyItem(
                  id: '55555555-5555-5555-5555-555555555503',
                  name: 'Large Trash Bags',
                  description: 'Kitchen liners',
                  maximumQuantity: 1,
                ),
              ],
              onSubmit: (draft) async => submitted = draft,
            ),
          ),
        ),
      );

      expect(find.text('Toilet Paper'), findsNothing);
      expect(find.byKey(const Key('increase-toilet')), findsNothing);
      expect(find.text('Small Trash Bags'), findsOneWidget);
      expect(find.text('Large Trash Bags'), findsOneWidget);

      await tester.tap(find.byKey(
        const Key('increase-55555555-5555-5555-5555-555555555502'),
      ));
      await tester.pump();
      await tester.tap(find.text('Submit request'));
      await tester.pumpAndSettle();

      expect(
        submitted?.quantities.containsKey(
          '55555555-5555-5555-5555-555555555501',
        ),
        isNot(true),
      );
      expect(
        submitted?.quantities['55555555-5555-5555-5555-555555555502'],
        1,
      );
      final itemIds = ((submitted?.toJson()['items'] as List?) ?? const [])
          .map((item) => (item as Map)['supplyItemId'])
          .toList();
      expect(itemIds, isNot(contains('55555555-5555-5555-5555-555555555501')));
      expect(itemIds, contains('55555555-5555-5555-5555-555555555502'));
    },
  );
}
