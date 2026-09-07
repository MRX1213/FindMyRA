import 'package:flutter/material.dart';
import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/features/communication/data/chat_models.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';

class ChatComposer extends StatefulWidget {
  const ChatComposer({super.key, required this.onSend, this.isSending = false});

  final Future<void> Function(String body) onSend;
  final bool isSending;

  @override
  State<ChatComposer> createState() => _ChatComposerState();
}

class _ChatComposerState extends State<ChatComposer> {
  final _controller = TextEditingController();

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  Future<void> _send() async {
    final body = _controller.text.trim();
    if (body.isEmpty || widget.isSending) return;
    try {
      await widget.onSend(body);
      if (mounted) _controller.clear();
    } catch (_) {
      // The screen reports the error; keep the draft available for retry.
    }
  }

  @override
  Widget build(BuildContext context) {
    return ColoredBox(
      color: Theme.of(context).colorScheme.surface,
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.fromLTRB(12, 10, 8, 10),
          child: Row(
            children: [
              Expanded(
                child: TextField(
                  controller: _controller,
                  maxLength: 4000,
                  minLines: 1,
                  maxLines: 4,
                  textCapitalization: TextCapitalization.sentences,
                  decoration: const InputDecoration(
                    hintText: 'Message your community…',
                    counterText: '',
                  ),
                  onSubmitted: (_) => _send(),
                ),
              ),
              IconButton.filled(
                onPressed: widget.isSending ? null : _send,
                icon: widget.isSending
                    ? const SizedBox.square(
                        dimension: 18,
                        child: CircularProgressIndicator(strokeWidth: 2))
                    : const Icon(Icons.send_rounded),
                tooltip: 'Send message',
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class ConversationCard extends StatelessWidget {
  const ConversationCard({
    super.key,
    required this.title,
    required this.preview,
    required this.isGroup,
    required this.canManageMembers,
    this.onTap,
    this.onManageMembers,
  });

  final String title;
  final String preview;
  final bool isGroup;
  final bool canManageMembers;
  final VoidCallback? onTap;
  final VoidCallback? onManageMembers;

  @override
  Widget build(BuildContext context) {
    return Card(
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(20),
        child: Padding(
          padding: const EdgeInsets.all(15),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              isGroup
                  ? Container(
                      width: 50,
                      height: 50,
                      decoration: BoxDecoration(
                        color: PittColors.paleGold,
                        borderRadius: BorderRadius.circular(16),
                      ),
                      child: const Icon(Icons.groups_2_outlined,
                          color: PittColors.deepNavy),
                    )
                  : PittInitialsAvatar(label: title, size: 50),
              const SizedBox(width: 13),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(title, style: Theme.of(context).textTheme.titleMedium),
                    const SizedBox(height: 4),
                    Text(
                      preview,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: Theme.of(context).textTheme.bodySmall?.copyWith(
                            color:
                                Theme.of(context).colorScheme.onSurfaceVariant,
                            height: 1.35,
                          ),
                    ),
                    const SizedBox(height: 10),
                    Wrap(
                      spacing: 7,
                      runSpacing: 7,
                      children: [
                        _ConversationTag(
                          icon: isGroup
                              ? Icons.groups
                              : Icons.chat_bubble_outline,
                          label: isGroup ? 'Group' : 'Direct',
                        ),
                        if (canManageMembers)
                          ActionChip(
                            avatar: const Icon(
                                Icons.admin_panel_settings_outlined,
                                size: 16),
                            label: const Text('Manage users'),
                            onPressed: onManageMembers,
                          ),
                      ],
                    ),
                  ],
                ),
              ),
              const Padding(
                padding: EdgeInsets.only(top: 12),
                child: Icon(Icons.chevron_right_rounded,
                    color: PittColors.deepNavy),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class RaCollaborationForm extends StatefulWidget {
  const RaCollaborationForm({
    super.key,
    required this.options,
    required this.onCreateGroup,
    required this.onCreateDirect,
    this.isSubmitting = false,
  });

  final RaCollaborationOptions options;
  final Future<void> Function(
      String hallId, String title, List<String> memberIds) onCreateGroup;
  final Future<void> Function(String targetUserId) onCreateDirect;
  final bool isSubmitting;

  @override
  State<RaCollaborationForm> createState() => _RaCollaborationFormState();
}

class _RaCollaborationFormState extends State<RaCollaborationForm> {
  final _title = TextEditingController();
  final Set<String> _selected = {};
  String? _hallId;

  @override
  void initState() {
    super.initState();
    _hallId = widget.options.halls.firstOrNull?.id;
    _title.addListener(_refresh);
  }

  void _refresh() => setState(() {});

  @override
  void dispose() {
    _title.removeListener(_refresh);
    _title.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final hall =
        widget.options.halls.where((item) => item.id == _hallId).firstOrNull;
    return ListView(
      padding: const EdgeInsets.all(20),
      children: [
        Text('Building RA group',
            style: Theme.of(context).textTheme.headlineSmall),
        const Text(
            'Only active RAs assigned to this building can be selected.'),
        const SizedBox(height: 12),
        if (widget.options.halls.length > 1)
          DropdownButtonFormField<String>(
            initialValue: _hallId,
            decoration: const InputDecoration(labelText: 'Building'),
            items: widget.options.halls
                .map((item) =>
                    DropdownMenuItem(value: item.id, child: Text(item.name)))
                .toList(),
            onChanged: widget.isSubmitting
                ? null
                : (value) => setState(() {
                      _hallId = value;
                      _selected.clear();
                    }),
          ),
        TextField(
          controller: _title,
          maxLength: 200,
          decoration: const InputDecoration(labelText: 'Group name'),
        ),
        ...?hall?.eligibleRas.map((ra) => CheckboxListTile(
              value: _selected.contains(ra.id),
              title: Text(ra.displayName),
              onChanged: widget.isSubmitting
                  ? null
                  : (selected) => setState(() {
                        selected == true
                            ? _selected.add(ra.id)
                            : _selected.remove(ra.id);
                      }),
            )),
        FilledButton.icon(
          onPressed: widget.isSubmitting ||
                  _hallId == null ||
                  _title.text.trim().isEmpty
              ? null
              : () => widget.onCreateGroup(
                  _hallId!, _title.text.trim(), _selected.toList()),
          icon: const Icon(Icons.group_add_outlined),
          label: const Text('Create RA group'),
        ),
        const Divider(height: 36),
        Text('Direct message an RA',
            style: Theme.of(context).textTheme.titleLarge),
        ...widget.options.directTargets.map((ra) => Semantics(
              button: true,
              label: 'Message ${ra.displayName}',
              child: ListTile(
                title: Text(ra.displayName),
                trailing: const Icon(Icons.chat_bubble_outline),
                onTap: widget.isSubmitting
                    ? null
                    : () => widget.onCreateDirect(ra.id),
              ),
            )),
      ],
    );
  }
}

class SectionGroupCreationForm extends StatefulWidget {
  const SectionGroupCreationForm({
    super.key,
    required this.options,
    required this.onCreate,
    this.isSubmitting = false,
  });

  final SectionGroupOptions options;
  final Future<void> Function(String sectionId, String title) onCreate;
  final bool isSubmitting;

  @override
  State<SectionGroupCreationForm> createState() =>
      _SectionGroupCreationFormState();
}

class _SectionGroupCreationFormState extends State<SectionGroupCreationForm> {
  final _titleController = TextEditingController();
  String? _sectionId;

  @override
  void initState() {
    super.initState();
    _sectionId = widget.options.sections.firstOrNull?.id;
    _titleController.addListener(_refresh);
  }

  void _refresh() => setState(() {});

  @override
  void dispose() {
    _titleController
      ..removeListener(_refresh)
      ..dispose();
    super.dispose();
  }

  Future<void> _create() async {
    final title = _titleController.text.trim();
    final sectionId = _sectionId;
    if (!widget.options.canCreateGroup ||
        sectionId == null ||
        title.isEmpty ||
        widget.isSubmitting) {
      return;
    }
    await widget.onCreate(sectionId, title);
  }

  @override
  Widget build(BuildContext context) {
    final atLimit = widget.options.groupLimit != null &&
        widget.options.activeGroupCount >= widget.options.groupLimit!;
    final canSubmit = widget.options.canCreateGroup &&
        _sectionId != null &&
        _titleController.text.trim().isNotEmpty &&
        !widget.isSubmitting;

    return ListView(
      padding: const EdgeInsets.all(20),
      shrinkWrap: true,
      children: [
        Text('Create a section group',
            style: Theme.of(context).textTheme.headlineSmall),
        const SizedBox(height: 6),
        Text(
          widget.options.groupLimit == null
              ? 'Create groups for sections in your assigned residence halls.'
              : 'RAs may create one group for their assigned section.',
        ),
        if (atLimit) ...[
          const SizedBox(height: 16),
          const PittInfoBanner(
            icon: Icons.info_outline,
            title: 'RA group limit reached',
            body: 'You already have one active section group.',
            gold: true,
          ),
        ],
        if (!atLimit) ...[
          const SizedBox(height: 18),
          DropdownButtonFormField<String>(
            initialValue: _sectionId,
            decoration: const InputDecoration(labelText: 'Section'),
            items: widget.options.sections
                .map((section) => DropdownMenuItem(
                      value: section.id,
                      child: Text(section.label),
                    ))
                .toList(),
            onChanged: widget.isSubmitting
                ? null
                : (value) => setState(() => _sectionId = value),
          ),
          const SizedBox(height: 14),
          TextField(
            controller: _titleController,
            maxLength: 200,
            textCapitalization: TextCapitalization.sentences,
            decoration: const InputDecoration(
              labelText: 'Group name',
              hintText: 'North A floor updates',
            ),
          ),
        ],
        const SizedBox(height: 18),
        FilledButton.icon(
          onPressed: canSubmit ? _create : null,
          icon: widget.isSubmitting
              ? const SizedBox.square(
                  dimension: 18,
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              : const Icon(Icons.group_add_outlined),
          label: const Text('Create group'),
        ),
      ],
    );
  }
}

class GroupRosterPanel extends StatefulWidget {
  const GroupRosterPanel({
    super.key,
    required this.roster,
    required this.onAdd,
    required this.onRemove,
    this.onClose,
  });

  final GroupRoster roster;
  final Future<void> Function(String userId) onAdd;
  final Future<void> Function(String userId) onRemove;
  final VoidCallback? onClose;

  @override
  State<GroupRosterPanel> createState() => _GroupRosterPanelState();
}

class _GroupRosterPanelState extends State<GroupRosterPanel> {
  String? _busyUserId;

  Future<void> _run(
      String userId, Future<void> Function(String userId) action) async {
    setState(() => _busyUserId = userId);
    try {
      await action(userId);
    } finally {
      if (mounted) setState(() => _busyUserId = null);
    }
  }

  @override
  Widget build(BuildContext context) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Row(
          children: [
            Expanded(
              child: Text('Group members',
                  style: Theme.of(context).textTheme.headlineSmall),
            ),
            if (widget.onClose != null)
              IconButton(
                onPressed: widget.onClose,
                tooltip: 'Close group members',
                icon: const Icon(Icons.close_rounded),
              ),
          ],
        ),
        const SizedBox(height: 4),
        Text(widget.roster.title),
        const SizedBox(height: 14),
        for (final member in widget.roster.members)
          ListTile(
            leading: PittInitialsAvatar(label: member.displayName, size: 42),
            title: Text(member.displayName),
            subtitle: Text(member.isModerator
                ? '${member.role} · Group moderator'
                : member.role),
            trailing: member.canRemove
                ? IconButton(
                    key: Key('remove-${member.id}'),
                    onPressed: _busyUserId == null
                        ? () => _run(member.id, widget.onRemove)
                        : null,
                    tooltip: 'Remove ${member.displayName}',
                    icon: _busyUserId == member.id
                        ? const SizedBox.square(
                            dimension: 18,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Icon(Icons.person_remove_outlined),
                  )
                : null,
          ),
        const Divider(height: 28),
        Text(
            widget.roster.type == 'BuildingRaGroup'
                ? 'RAs in this building'
                : 'Students in this section',
            style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 6),
        if (widget.roster.eligibleStudents.isEmpty)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 16),
            child: Text(
              widget.roster.type == 'BuildingRaGroup'
                  ? widget.roster.members.any((member) => member.role == 'RA')
                      ? 'Every eligible RA is already in this group.'
                      : 'No other active RAs are assigned to this building.'
                  : widget.roster.members
                          .any((member) => member.role == 'Student')
                      ? 'Every eligible student is already in this group.'
                      : 'No active students are assigned to this section.',
            ),
          ),
        for (final student in widget.roster.eligibleStudents)
          ListTile(
            leading: PittInitialsAvatar(label: student.displayName, size: 42),
            title: Text(student.displayName),
            subtitle: Text(widget.roster.type == 'BuildingRaGroup'
                ? 'Eligible RA'
                : 'Eligible student'),
            trailing: IconButton.filledTonal(
              key: Key('add-${student.id}'),
              onPressed: _busyUserId == null
                  ? () => _run(student.id, widget.onAdd)
                  : null,
              tooltip: 'Add ${student.displayName}',
              icon: _busyUserId == student.id
                  ? const SizedBox.square(
                      dimension: 18,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    )
                  : const Icon(Icons.person_add_outlined),
            ),
          ),
      ],
    );
  }
}

class _ConversationTag extends StatelessWidget {
  const _ConversationTag({
    required this.icon,
    required this.label,
  });

  final IconData icon;
  final String label;

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 5),
      decoration: BoxDecoration(
        color: PittColors.paleBlue,
        borderRadius: BorderRadius.circular(999),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 14, color: PittColors.deepNavy),
          const SizedBox(width: 5),
          Text(
            label,
            style: Theme.of(context).textTheme.labelSmall?.copyWith(
                  color: PittColors.deepNavy,
                  fontWeight: FontWeight.w800,
                ),
          ),
        ],
      ),
    );
  }
}
