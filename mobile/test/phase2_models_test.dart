import 'package:findmyra_mobile/features/communication/data/chat_models.dart';
import 'package:findmyra_mobile/features/requests/data/request_models.dart';
import 'package:findmyra_mobile/features/requests/data/request_repository.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  test('SupplyItem parses catalog limits', () {
    final item = SupplyItem.fromJson({
      'id': 'item-1',
      'name': 'Small Trash Bags',
      'description': 'Bathroom bin liners',
      'defaultMaximumQuantity': 3,
    });

    expect(item.name, 'Small Trash Bags');
    expect(item.maximumQuantity, 3);
  });

  test('Supply draft includes only positive quantities', () {
    const draft = SupplyRequestDraft(
      quantities: {'toilet': 2, 'small-bags': 0, 'large-bags': 1},
      notes: 'Please leave at the desk.',
    );

    expect(draft.toJson()['items'], [
      {'supplyItemId': 'toilet', 'quantity': 2},
      {'supplyItemId': 'large-bags', 'quantity': 1},
    ]);
  });

  test('Supply API error message is preserved for quota feedback', () {
    expect(
      supplyRequestApiMessage({
        'code': 'SUPPLY_REQUEST_DAILY_LIMIT_REACHED',
        'message': 'A student account can submit one request today.',
      }),
      'A student account can submit one request today.',
    );
    expect(supplyRequestApiMessage({'message': '   '}), isNull);
    expect(supplyRequestApiMessage('not an API error'), isNull);
  });

  test('Conversation parses capabilities and last message', () {
    final conversation = ConversationSummary.fromJson({
      'id': 'conversation-1',
      'title': 'North A Community',
      'type': 'SectionGroup',
      'sectionId': 'north-a',
      'canManageMembers': true,
      'lastMessage': {
        'body': 'Office hours start at six.',
        'senderDisplayName': 'Alex RA',
        'createdAt': '2026-07-30T12:00:00Z',
      },
    });

    expect(conversation.isGroup, isTrue);
    expect(conversation.canManageMembers, isTrue);
    expect(conversation.lastMessage?.senderDisplayName, 'Alex RA');
  });

  test('Conversation does not infer management rights from moderator state',
      () {
    final conversation = ConversationSummary.fromJson({
      'id': 'conversation-2',
      'title': 'RA-created group',
      'type': 'SectionGroup',
      'sectionId': 'north-a',
      'isModerator': true,
    });

    expect(conversation.canManageMembers, isFalse);
  });

  test('Conversation supplies a safe title for legacy rows', () {
    final conversation = ConversationSummary.fromJson({
      'id': 'legacy',
      'type': 'SectionGroup',
      'title': null,
      'canManageMembers': false,
    });

    expect(conversation.title, 'Group chat');
  });

  test('Section group options parse RA limits and assigned sections', () {
    final options = SectionGroupOptions.fromJson({
      'canCreateGroup': true,
      'activeGroupCount': 0,
      'groupLimit': 1,
      'sections': [
        {
          'id': 'north-a',
          'name': 'North A',
          'residenceHallId': 'north-hall',
          'residenceHallName': 'North Residence Hall',
        },
      ],
    });

    expect(options.canCreateGroup, isTrue);
    expect(options.groupLimit, 1);
    expect(options.sections.single.label, 'North Residence Hall · North A');
  });

  test('Group roster parses current and eligible students', () {
    final roster = GroupRoster.fromJson({
      'id': 'group-1',
      'sectionId': 'north-a',
      'title': 'North A Community',
      'members': [
        {
          'id': 'ra-1',
          'displayName': 'RA One',
          'role': 'RA',
          'isModerator': true,
          'canRemove': false,
        },
      ],
      'eligibleStudents': [
        {'id': 'student-1', 'displayName': 'Student One', 'role': 'Student'},
      ],
    });

    expect(roster.members.single.isModerator, isTrue);
    expect(roster.eligibleStudents.single.displayName, 'Student One');
  });

  test('Supply request summary parses detailed line items', () {
    final request = SupplyRequestSummary.fromJson({
      'id': 'request-1',
      'status': 'Submitted',
      'createdAt': '2026-07-30T12:00:00Z',
      'notes': 'Front desk pickup',
      'items': [
        {'name': 'Large Trash Bags', 'quantity': 1},
      ],
    });

    expect(request.items.single.name, 'Large Trash Bags');
    expect(request.status, 'Submitted');
  });
}
