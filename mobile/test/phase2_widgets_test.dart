import 'package:findmyra_mobile/features/communication/data/chat_models.dart';
import 'package:findmyra_mobile/features/communication/presentation/communication_widgets.dart';
import 'package:findmyra_mobile/features/admin/presentation/housing_admin_widgets.dart';
import 'package:findmyra_mobile/features/requests/data/request_models.dart';
import 'package:findmyra_mobile/features/requests/data/task_models.dart';
import 'package:findmyra_mobile/features/requests/presentation/request_widgets.dart';
import 'package:findmyra_mobile/features/requests/presentation/student_home_screen.dart';
import 'package:findmyra_mobile/shared/widgets/main_shell.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

void main() {
  testWidgets('Housing Admin exposes student account provisioning action',
      (tester) async {
    var pressed = false;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: HousingAdminAccountAction(onPressed: () => pressed = true),
        ),
      ),
    );

    expect(find.text('Create student account'), findsOneWidget);
    await tester.tap(find.text('Create student account'));
    expect(pressed, isTrue);
  });

  testWidgets('Pitt hero header exposes brand and page context',
      (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: Scaffold(
          body: PittHeroHeader(
            eyebrow: 'PITT RESIDENCE LIFE',
            title: 'Hello, Panther!',
            subtitle: 'What can we help with today?',
          ),
        ),
      ),
    );

    expect(find.text('PITT RESIDENCE LIFE'), findsOneWidget);
    expect(find.text('Hello, Panther!'), findsOneWidget);
    expect(find.text('What can we help with today?'), findsOneWidget);
    expect(find.text('PITT'), findsOneWidget);
    final systemUi = tester.widget<AnnotatedRegion<SystemUiOverlayStyle>>(
      find.byType(AnnotatedRegion<SystemUiOverlayStyle>),
    );
    expect(systemUi.value.statusBarIconBrightness, Brightness.light);
  });

  testWidgets('Pitt hero header keeps content below the status bar',
      (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: MediaQuery(
          data: MediaQueryData(padding: EdgeInsets.only(top: 44)),
          child: Scaffold(
            body: PittHeroHeader(
              eyebrow: 'Pitt Residence Life',
              title: 'Hello, Panther!',
              subtitle: 'What do you need today?',
            ),
          ),
        ),
      ),
    );

    expect(
      tester.getTopLeft(find.text('PITT RESIDENCE LIFE')).dy,
      greaterThanOrEqualTo(44),
    );
  });

  testWidgets('student request dashboard separates supplies and vacuum',
      (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: StudentRequestsDashboard(
          supplyContent: Text('Supply form'),
          vacuumContent: Text('Vacuum form'),
          activityContent: Text('Request activity'),
        ),
      ),
    );

    expect(find.text('Supplies'), findsOneWidget);
    expect(find.text('Vacuum'), findsOneWidget);
    expect(find.text('Activity'), findsOneWidget);
    expect(find.text('Supply form'), findsOneWidget);

    await tester.tap(find.text('Vacuum'));
    await tester.pumpAndSettle();
    expect(find.text('Vacuum form'), findsOneWidget);
  });

  testWidgets('student supplies use one request action for the supply catalog',
      (tester) async {
    var supplyTapCount = 0;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: StudentRequestSection(
            items: const [
              SupplyItem(
                id: 'trash-small',
                name: 'Small Trash Bags',
                description: 'Small bags',
                maximumQuantity: 2,
              ),
              SupplyItem(
                id: 'trash-large',
                name: 'Large Trash Bags',
                description: 'Large bags',
                maximumQuantity: 2,
              ),
              SupplyItem(
                id: 'toilet-paper',
                name: 'Toilet Paper',
                description: 'Rolls',
                maximumQuantity: 4,
              ),
              SupplyItem(
                id: 'vacuum',
                name: 'Vacuum',
                description: 'Checkout',
                maximumQuantity: 1,
              ),
            ],
            onOpenSupplyRequest: (_) => supplyTapCount++,
            onOpenItem: (_, __) {},
          ),
        ),
      ),
    );

    expect(find.text('Request Supplies'), findsNWidgets(2));
    expect(find.text('Trash Bags'), findsNothing);
    expect(find.text('Toilet Paper'), findsNothing);
    expect(find.text('Vacuum'), findsOneWidget);

    await tester.tap(find.text('Trash bags, toilet paper, and more'));
    expect(supplyTapCount, 1);
  });

  test('role navigation labels match the account type', () {
    expect(
      navigationLabelsForRole('Student'),
      ['Home', 'Conversations', 'Profile'],
    );
    expect(
      navigationLabelsForRole('RA'),
      ['Tasks', 'Messages', 'Profile'],
    );
  });

  testWidgets('RA tasks dashboard separates requests and RD tasks',
      (tester) async {
    var completed = false;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: RaTasksDashboard(
            studentRequests: const Text('Student request queue'),
            tasks: const [
              RdTaskSummary(
                id: 'task-1',
                title: 'Inspect North A common area',
                description: 'Check the shared space.',
                status: 'Open',
                priority: 'Normal',
              ),
            ],
            onComplete: (_) async => completed = true,
          ),
        ),
      ),
    );

    expect(find.text('Student Requests'), findsOneWidget);
    expect(find.text('RD Tasks'), findsOneWidget);
    expect(find.text('Student request queue'), findsOneWidget);

    await tester.tap(find.text('RD Tasks'));
    await tester.pumpAndSettle();
    expect(find.text('Inspect North A common area'), findsOneWidget);
    expect(find.text('Complete'), findsOneWidget);

    await tester.tap(find.text('Complete'));
    await tester.pumpAndSettle();
    expect(completed, isTrue);
  });

  testWidgets('vacuum panel communicates separate checkout workflow',
      (tester) async {
    await tester.pumpWidget(
      const MaterialApp(home: Scaffold(body: VacuumRequestPanel())),
    );

    expect(find.text('Vacuum checkout'), findsOneWidget);
    expect(find.text('Preferred pickup'), findsOneWidget);
    expect(find.text('Expected duration'), findsOneWidget);
  });

  testWidgets('conversation card distinguishes group chat and permissions',
      (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: Scaffold(
          body: ConversationCard(
            title: 'North A Community',
            preview: 'Office hours start at six.',
            isGroup: true,
            canManageMembers: true,
          ),
        ),
      ),
    );

    expect(find.text('Group'), findsOneWidget);
    expect(find.text('Manage users'), findsOneWidget);
  });

  testWidgets('student RA direct chat is clearly labeled and opens',
      (tester) async {
    var opened = false;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: ConversationCard(
            title: 'Dev RA Fesenmyer Floor 1 North',
            preview: 'Start the conversation',
            isGroup: false,
            canManageMembers: false,
            onTap: () => opened = true,
          ),
        ),
      ),
    );

    expect(find.text('Dev RA Fesenmyer Floor 1 North'), findsOneWidget);
    expect(find.text('Direct'), findsOneWidget);
    expect(find.text('Manage users'), findsNothing);
    await tester.tap(find.text('Dev RA Fesenmyer Floor 1 North'));
    expect(opened, isTrue);
  });

  testWidgets('RA direct chat is rendered as a direct conversation',
      (tester) async {
    const conversation = ConversationSummary(
      id: 'ra-direct-1',
      title: 'Alex RA',
      type: 'RaDirect',
      canManageMembers: false,
    );

    expect(conversation.isGroup, isFalse);
    await tester.pumpWidget(MaterialApp(
      home: Scaffold(
        body: ConversationCard(
          title: conversation.title,
          preview: 'Start the conversation',
          isGroup: conversation.isGroup,
          canManageMembers: conversation.canManageMembers,
          onTap: () {},
        ),
      ),
    ));
    expect(find.text('Direct'), findsOneWidget);
    expect(find.text('Group'), findsNothing);
  });

  testWidgets('RA collaboration form creates building groups and direct chats',
      (tester) async {
    String? directTarget;
    List<String>? groupMembers;
    await tester.pumpWidget(MaterialApp(
      home: Scaffold(
        body: RaCollaborationForm(
          options: const RaCollaborationOptions(
            halls: [
              RaHallOption(
                id: 'hall-1',
                name: 'North Hall',
                eligibleRas: [RaOption(id: 'ra-2', displayName: 'Alex RA')],
              ),
            ],
            directTargets: [RaOption(id: 'ra-2', displayName: 'Alex RA')],
          ),
          onCreateGroup: (_, __, members) async => groupMembers = members,
          onCreateDirect: (target) async => directTarget = target,
        ),
      ),
    ));

    expect(find.text('Building RA group'), findsOneWidget);
    expect(find.text('Direct message an RA'), findsOneWidget);
    await tester.enterText(find.byType(TextField), 'North RA Team');
    await tester.tap(find.byType(CheckboxListTile));
    await tester.pump();
    await tester.tap(find.text('Create RA group'));
    await tester.pump();
    expect(groupMembers, ['ra-2']);

    await tester.tap(find.bySemanticsLabel('Message Alex RA'));
    await tester.pump();
    expect(directTarget, 'ra-2');
  });

  testWidgets('section group form creates in an assigned section',
      (tester) async {
    String? submittedSection;
    String? submittedTitle;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: SectionGroupCreationForm(
            options: const SectionGroupOptions(
              canCreateGroup: true,
              activeGroupCount: 0,
              groupLimit: 1,
              sections: [
                SectionGroupOption(
                  id: 'north-a',
                  name: 'North A',
                  residenceHallId: 'north-hall',
                  residenceHallName: 'North Residence Hall',
                ),
              ],
            ),
            onCreate: (sectionId, title) async {
              submittedSection = sectionId;
              submittedTitle = title;
            },
          ),
        ),
      ),
    );

    expect(find.text('North Residence Hall · North A'), findsOneWidget);
    await tester.enterText(find.byType(TextField), '  Floor updates  ');
    await tester.ensureVisible(find.text('Create group'));
    await tester.pump();
    await tester.tap(find.text('Create group'));
    await tester.pumpAndSettle();

    expect(submittedSection, 'north-a');
    expect(submittedTitle, 'Floor updates');
  });

  testWidgets('section group form explains the RA one-group limit',
      (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: SectionGroupCreationForm(
            options: const SectionGroupOptions(
              canCreateGroup: false,
              activeGroupCount: 1,
              groupLimit: 1,
              sections: [],
            ),
            onCreate: (_, __) async {},
          ),
        ),
      ),
    );

    expect(find.text('RA group limit reached'), findsOneWidget);
    expect(
      tester.widget<FilledButton>(find.byType(FilledButton)).onPressed,
      isNull,
    );
  });

  testWidgets('conversation card exposes a working manage users action',
      (tester) async {
    var managed = false;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: ConversationCard(
            title: 'Dorn 3rd Floor',
            preview: 'Section C updates',
            isGroup: true,
            canManageMembers: true,
            onManageMembers: () => managed = true,
          ),
        ),
      ),
    );

    expect(find.text('Manage users'), findsOneWidget);
    await tester.tap(find.text('Manage users'));
    expect(managed, isTrue);
  });

  testWidgets('group roster adds and removes eligible students',
      (tester) async {
    String? added;
    String? removed;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: GroupRosterPanel(
            roster: const GroupRoster(
              id: 'group-1',
              sectionId: 'north-a',
              title: 'North A Community',
              members: [
                GroupMember(
                  id: 'student-1',
                  displayName: 'Student One',
                  role: 'Student',
                  canRemove: true,
                ),
              ],
              eligibleStudents: [
                GroupMember(
                  id: 'student-2',
                  displayName: 'Student Two',
                  role: 'Student',
                ),
              ],
            ),
            onAdd: (id) async => added = id,
            onRemove: (id) async => removed = id,
          ),
        ),
      ),
    );

    await tester.tap(find.byKey(const Key('remove-student-1')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('add-student-2')));
    await tester.pumpAndSettle();
    expect(removed, 'student-1');
    expect(added, 'student-2');
  });

  testWidgets('group roster exposes an accessible close action',
      (tester) async {
    var closed = false;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: GroupRosterPanel(
            roster: const GroupRoster(
              id: 'group-1',
              sectionId: 'south-a',
              title: 'First year quad',
              members: [],
              eligibleStudents: [],
            ),
            onAdd: (_) async {},
            onRemove: (_) async {},
            onClose: () => closed = true,
          ),
        ),
      ),
    );

    expect(find.byTooltip('Close group members'), findsOneWidget);
    await tester.tap(find.byTooltip('Close group members'));

    expect(closed, isTrue);
  });

  testWidgets('group roster explains when the section has no active students',
      (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: GroupRosterPanel(
            roster: const GroupRoster(
              id: 'group-1',
              sectionId: 'south-a',
              title: 'First year quad',
              members: [
                GroupMember(
                  id: 'rd-1',
                  displayName: 'South Hall RD',
                  role: 'RD',
                  isModerator: true,
                ),
              ],
              eligibleStudents: [],
            ),
            onAdd: (_) async {},
            onRemove: (_) async {},
          ),
        ),
      ),
    );

    expect(
      find.text('No active students are assigned to this section.'),
      findsOneWidget,
    );
    expect(
      find.text('Every eligible student is already in this group.'),
      findsNothing,
    );
  });

  testWidgets('supply form submits toilet paper and trash bags together',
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
                id: 'toilet',
                name: 'Toilet Paper',
                description: 'Roll pack',
                maximumQuantity: 10,
              ),
              SupplyItem(
                id: 'small',
                name: 'Small Trash Bags',
                description: 'Bathroom liners',
                maximumQuantity: 3,
              ),
              SupplyItem(
                id: 'large',
                name: 'Large Trash Bags',
                description: 'Kitchen liners',
                maximumQuantity: 2,
              ),
            ],
            onSubmit: (draft) async => submitted = draft,
          ),
        ),
      ),
    );

    expect(find.text('Small Trash Bags'), findsOneWidget);
    expect(find.text('Large Trash Bags'), findsOneWidget);
    expect(find.text('1 request per UTC day • 2 per ISO week'), findsOneWidget);
    expect(find.text('Up to 10'), findsOneWidget);
    await tester.ensureVisible(find.text('Submit request'));
    await tester.pumpAndSettle();
    expect(
      tester.widget<FilledButton>(find.byType(FilledButton)).onPressed,
      isNull,
    );

    await tester.ensureVisible(find.byKey(const Key('increase-toilet')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('increase-toilet')));
    await tester.pump();
    await tester.ensureVisible(find.byKey(const Key('increase-small')));
    await tester.tap(find.byKey(const Key('increase-small')));
    await tester.ensureVisible(find.byKey(const Key('increase-large')));
    await tester.tap(find.byKey(const Key('increase-large')));
    await tester.ensureVisible(find.text('Submit request'));
    await tester.pumpAndSettle();
    expect(
      tester.widget<FilledButton>(find.byType(FilledButton)).onPressed,
      isNotNull,
    );
    await tester.tap(find.text('Submit request'));
    await tester.pumpAndSettle();

    expect(submitted?.quantities['toilet'], 1);
    expect(submitted?.quantities['small'], 1);
    expect(submitted?.quantities['large'], 1);
    expect(submitted?.toJson()['items'], hasLength(3));
  });

  testWidgets('supply notes filter unsafe control characters', (tester) async {
    SupplyRequestDraft? submitted;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: SupplyRequestForm(
            items: const [
              SupplyItem(
                id: 'toilet',
                name: 'Toilet Paper',
                description: 'Roll pack',
                maximumQuantity: 10,
              ),
            ],
            onSubmit: (draft) async => submitted = draft,
          ),
        ),
      ),
    );

    await tester.tap(find.byKey(const Key('increase-toilet')));
    await tester.enterText(
      find.byType(TextField),
      "Door 4\u0000'); DROP TABLE supply_requests; --\u001b",
    );
    await tester.tap(find.text('Submit request'));
    await tester.pumpAndSettle();

    expect(submitted?.notes, "Door 4'); DROP TABLE supply_requests; --");
  });

  testWidgets('RA can open a request and mark it fulfilled', (tester) async {
    var fulfilled = false;
    final request = SupplyRequestSummary(
      id: 'request-1',
      status: 'Submitted',
      createdAt: DateTime.utc(2026, 7, 30, 12),
      notes: 'Please leave the items at the front desk.',
      items: [
        const SupplyRequestLine(name: 'Toilet Paper', quantity: 2),
        const SupplyRequestLine(name: 'Small Trash Bags', quantity: 1),
      ],
    );

    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: SupplyRequestDetailSheet(
            request: request,
            canFulfill: true,
            onFulfill: () async => fulfilled = true,
          ),
        ),
      ),
    );

    expect(find.text('Request details'), findsOneWidget);
    expect(find.text('2× Toilet Paper'), findsOneWidget);
    expect(find.text('1× Small Trash Bags'), findsOneWidget);
    expect(
        find.text('Please leave the items at the front desk.'), findsOneWidget);
    expect(find.text('Mark as fulfilled'), findsOneWidget);

    await tester.tap(find.text('Mark as fulfilled'));
    await tester.pumpAndSettle();

    expect(fulfilled, isTrue);
  });

  testWidgets('chat composer trims and sends a message', (tester) async {
    String? sent;
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: ChatComposer(onSend: (value) async => sent = value),
        ),
      ),
    );

    await tester.enterText(find.byType(TextField), '  Please call me  ');
    await tester.tap(find.byIcon(Icons.send_rounded));
    await tester.pumpAndSettle();

    expect(sent, 'Please call me');
    expect(find.text('Please call me'), findsNothing);
  });

  testWidgets('chat composer retains text when sending fails', (tester) async {
    await tester.pumpWidget(
      MaterialApp(
        home: Scaffold(
          body: ChatComposer(onSend: (_) async => throw Exception('offline')),
        ),
      ),
    );

    await tester.enterText(find.byType(TextField), 'Keep this draft');
    await tester.tap(find.byIcon(Icons.send_rounded));
    await tester.pumpAndSettle();

    expect(find.text('Keep this draft'), findsOneWidget);
  });
}
