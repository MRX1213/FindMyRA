import 'dart:async';

import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/features/communication/data/chat_models.dart';
import 'package:findmyra_mobile/features/communication/data/chat_providers.dart';
import 'package:findmyra_mobile/features/communication/presentation/communication_widgets.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class CommunicationScreen extends ConsumerWidget {
  const CommunicationScreen({super.key});

  Future<void> _showCreateGroup(BuildContext context) async {
    final created = await showModalBottomSheet<ConversationSummary>(
      context: context,
      useRootNavigator: true,
      isScrollControlled: true,
      useSafeArea: true,
      showDragHandle: true,
      builder: (sheetContext) => SizedBox(
        height: MediaQuery.sizeOf(sheetContext).height * 0.78,
        child: const _CreateGroupSheet(),
      ),
    );

    if (created != null && context.mounted) {
      await Navigator.of(context).push(
        MaterialPageRoute<void>(
          builder: (_) => ConversationThreadScreen(conversation: created),
        ),
      );
    }
  }

  Future<void> _showRaCollaboration(BuildContext context) async {
    final created = await showModalBottomSheet<ConversationSummary>(
      context: context,
      useRootNavigator: true,
      isScrollControlled: true,
      useSafeArea: true,
      showDragHandle: true,
      builder: (sheetContext) => SizedBox(
        height: MediaQuery.sizeOf(sheetContext).height * 0.82,
        child: const _RaCollaborationSheet(),
      ),
    );
    if (created != null && context.mounted) {
      await Navigator.of(context).push(MaterialPageRoute<void>(
        builder: (_) => ConversationThreadScreen(conversation: created),
      ));
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(authControllerProvider).currentUser;
    final role = user?.role ?? 'Unknown';
    final conversations = ref.watch(conversationsProvider);
    final canRequestGroupOptions =
        role == 'RA' || role == 'RD' || role == 'HousingAdmin';
    final groupOptions =
        canRequestGroupOptions ? ref.watch(sectionGroupOptionsProvider) : null;
    final canCreateGroup = groupOptions?.hasValue == true &&
        groupOptions!.requireValue.canCreateGroup;
    final canCollaborateWithRas = role == 'RA';

    return Scaffold(
      body: RefreshIndicator(
        onRefresh: () => ref.refresh(conversationsProvider.future),
        child: CustomScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          slivers: [
            SliverToBoxAdapter(child: _CommunicationHeader(role: role)),
            conversations.when(
              data: (items) => items.isEmpty
                  ? const SliverFillRemaining(
                      hasScrollBody: false,
                      child: Center(
                          child: Text('No conversations are available yet.')),
                    )
                  : SliverPadding(
                      padding: const EdgeInsets.fromLTRB(12, 4, 12, 24),
                      sliver: SliverList.separated(
                        itemCount: items.length,
                        separatorBuilder: (_, __) => const SizedBox(height: 4),
                        itemBuilder: (context, index) {
                          final item = items[index];
                          return ConversationCard(
                            title: item.title,
                            preview: item.lastMessage?.body ??
                                'Start the conversation',
                            isGroup: item.isGroup,
                            canManageMembers: item.canManageMembers,
                            onTap: () => Navigator.of(context).push(
                              MaterialPageRoute<void>(
                                builder: (_) => ConversationThreadScreen(
                                    conversation: item),
                              ),
                            ),
                            onManageMembers: item.canManageMembers
                                ? () => Navigator.of(context).push(
                                      MaterialPageRoute<void>(
                                        builder: (_) =>
                                            ConversationThreadScreen(
                                          conversation: item,
                                          openRoster: true,
                                        ),
                                      ),
                                    )
                                : null,
                          );
                        },
                      ),
                    ),
              loading: () => const SliverFillRemaining(
                child: Center(child: CircularProgressIndicator()),
              ),
              error: (_, __) => SliverFillRemaining(
                hasScrollBody: false,
                child: Center(
                  child: OutlinedButton.icon(
                    onPressed: () => ref.invalidate(conversationsProvider),
                    icon: const Icon(Icons.refresh),
                    label: const Text('Retry conversations'),
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
      floatingActionButton: canCreateGroup || canCollaborateWithRas
          ? Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                if (canCreateGroup)
                  FloatingActionButton.extended(
                    heroTag: 'new-section-group',
                    onPressed: () => _showCreateGroup(context),
                    icon: const Icon(Icons.group_add_outlined),
                    label: const Text('Section group'),
                  ),
                if (canCreateGroup && canCollaborateWithRas)
                  const SizedBox(height: 10),
                if (canCollaborateWithRas)
                  FloatingActionButton.extended(
                    heroTag: 'new-ra-chat',
                    onPressed: () => _showRaCollaboration(context),
                    icon: const Icon(Icons.forum_outlined),
                    label: const Text('RA chat'),
                  ),
              ],
            )
          : null,
    );
  }
}

class _RaCollaborationSheet extends ConsumerStatefulWidget {
  const _RaCollaborationSheet();

  @override
  ConsumerState<_RaCollaborationSheet> createState() =>
      _RaCollaborationSheetState();
}

class _RaCollaborationSheetState extends ConsumerState<_RaCollaborationSheet> {
  bool _isSubmitting = false;

  Future<void> _run(Future<ConversationSummary> Function() action) async {
    if (_isSubmitting) return;
    setState(() => _isSubmitting = true);
    try {
      final created = await action();
      ref.invalidate(conversationsProvider);
      if (mounted) Navigator.of(context).pop(created);
    } catch (_) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(const SnackBar(
          content: Text(
              'RA conversation could not be created. Check current assignments.'),
        ));
      }
    } finally {
      if (mounted) setState(() => _isSubmitting = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final options = ref.watch(raCollaborationOptionsProvider);
    return options.when(
      loading: () => const Center(child: CircularProgressIndicator()),
      error: (_, __) => Center(
          child: OutlinedButton.icon(
        onPressed: () => ref.invalidate(raCollaborationOptionsProvider),
        icon: const Icon(Icons.refresh),
        label: const Text('Retry RA options'),
      )),
      data: (value) => RaCollaborationForm(
        options: value,
        isSubmitting: _isSubmitting,
        onCreateGroup: (hallId, title, memberIds) => _run(() => ref
            .read(chatRepositoryProvider)
            .createBuildingRaGroup(hallId, title, memberIds)),
        onCreateDirect: (targetId) => _run(
            () => ref.read(chatRepositoryProvider).createRaDirect(targetId)),
      ),
    );
  }
}

class _CreateGroupSheet extends ConsumerStatefulWidget {
  const _CreateGroupSheet();

  @override
  ConsumerState<_CreateGroupSheet> createState() => _CreateGroupSheetState();
}

class _CreateGroupSheetState extends ConsumerState<_CreateGroupSheet> {
  bool _isSubmitting = false;

  Future<void> _create(String sectionId, String title) async {
    if (_isSubmitting) return;
    setState(() => _isSubmitting = true);
    try {
      final created = await ref
          .read(chatRepositoryProvider)
          .createSectionGroup(sectionId, title);
      ref.invalidate(conversationsProvider);
      ref.invalidate(sectionGroupOptionsProvider);
      if (mounted) Navigator.of(context).pop(created);
    } catch (_) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content: Text(
              'The group could not be created. Check your assignment and group limit.',
            ),
          ),
        );
      }
    } finally {
      if (mounted) setState(() => _isSubmitting = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final options = ref.watch(sectionGroupOptionsProvider);
    return options.when(
      loading: () => const Center(child: CircularProgressIndicator()),
      error: (_, __) => Center(
        child: OutlinedButton.icon(
          onPressed: () => ref.invalidate(sectionGroupOptionsProvider),
          icon: const Icon(Icons.refresh),
          label: const Text('Retry group options'),
        ),
      ),
      data: (value) => SectionGroupCreationForm(
        options: value,
        isSubmitting: _isSubmitting,
        onCreate: _create,
      ),
    );
  }
}

class _CommunicationHeader extends StatelessWidget {
  const _CommunicationHeader({required this.role});

  final String role;

  @override
  Widget build(BuildContext context) {
    final permissionText = switch (role) {
      'RD' =>
        'Full group controls are available for your assigned residence halls.',
      'RA' => 'You can moderate groups you create for your assigned section.',
      'Student' =>
        'Use chat to get your RA’s attention and coordinate with your section.',
      'HousingAdmin' => 'System-wide conversation oversight is available.',
      _ => 'Conversation access follows your active housing assignment.',
    };

    return Column(
      children: [
        PittHeroHeader(
          eyebrow: 'Pitt Housing Community',
          title: 'Messages & groups',
          subtitle: permissionText,
          trailing: const PittBrandMark(compact: true),
          padding: const EdgeInsets.fromLTRB(20, 18, 20, 20),
        ),
        const Padding(
          padding: EdgeInsets.fromLTRB(16, 16, 16, 10),
          child: PittInfoBanner(
            icon: Icons.privacy_tip_outlined,
            title: 'Keep private information out of chat',
            body:
                'Use messages for routine coordination—not emergencies or sensitive details.',
            gold: true,
          ),
        ),
      ],
    );
  }
}

class _EditMessageDialog extends StatefulWidget {
  const _EditMessageDialog({required this.initialBody});

  final String initialBody;

  @override
  State<_EditMessageDialog> createState() => _EditMessageDialogState();
}

class _EditMessageDialogState extends State<_EditMessageDialog> {
  late final TextEditingController _controller;

  @override
  void initState() {
    super.initState();
    _controller = TextEditingController(text: widget.initialBody);
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return AlertDialog(
      title: const Text('Edit message'),
      content: TextField(
        controller: _controller,
        autofocus: true,
        maxLength: 4000,
        maxLines: 5,
        decoration: const InputDecoration(labelText: 'Message'),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.of(context).pop(),
          child: const Text('Cancel'),
        ),
        FilledButton(
          onPressed: () => Navigator.of(context).pop(_controller.text),
          child: const Text('Save'),
        ),
      ],
    );
  }
}

class ConversationThreadScreen extends ConsumerStatefulWidget {
  const ConversationThreadScreen({
    super.key,
    required this.conversation,
    this.openRoster = false,
  });

  final ConversationSummary conversation;
  final bool openRoster;

  @override
  ConsumerState<ConversationThreadScreen> createState() =>
      _ConversationThreadScreenState();
}

class _ConversationThreadScreenState
    extends ConsumerState<ConversationThreadScreen> {
  bool _isSending = false;
  final _scrollController = ScrollController();

  @override
  void initState() {
    super.initState();
    _scrollController.addListener(_onScroll);
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      ref
          .read(liveMessagesProvider(widget.conversation.id).notifier)
          .setVisible(true);
      if (widget.openRoster && widget.conversation.canManageMembers) {
        _showRoster();
      }
    });
  }

  @override
  void dispose() {
    _scrollController
      ..removeListener(_onScroll)
      ..dispose();
    super.dispose();
  }

  void _onScroll() {
    if (!_scrollController.hasClients) return;
    // Reverse list: maxScrollExtent is older history.
    if (_scrollController.position.pixels >=
        _scrollController.position.maxScrollExtent - 80) {
      unawaited(ref
          .read(liveMessagesProvider(widget.conversation.id).notifier)
          .loadOlder());
    }
  }

  Future<void> _send(String body) async {
    setState(() => _isSending = true);
    try {
      await ref
          .read(chatRepositoryProvider)
          .sendMessage(widget.conversation.id, body);
      await ref
          .read(liveMessagesProvider(widget.conversation.id).notifier)
          .refresh();
      ref.invalidate(conversationsProvider);
    } catch (_) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
              content: Text('Message could not be sent. Please try again.')),
        );
      }
      rethrow;
    } finally {
      if (mounted) setState(() => _isSending = false);
    }
  }

  Future<void> _edit(ChatMessage message) async {
    final editedBody = await showDialog<String>(
      context: context,
      builder: (_) => _EditMessageDialog(initialBody: message.body),
    );
    if (editedBody == null || editedBody.trim() == message.body) return;

    try {
      await ref.read(chatRepositoryProvider).editMessage(
            widget.conversation.id,
            message.id,
            editedBody,
          );
      await ref
          .read(liveMessagesProvider(widget.conversation.id).notifier)
          .refresh(messageId: message.id);
      ref.invalidate(conversationsProvider);
    } catch (_) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('Message could not be edited.')),
        );
      }
    }
  }

  Future<void> _showRoster() async {
    await showModalBottomSheet<void>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      useRootNavigator: true,
      showDragHandle: true,
      backgroundColor: Theme.of(context).colorScheme.surface,
      clipBehavior: Clip.antiAlias,
      builder: (sheetContext) => SizedBox(
        height: MediaQuery.sizeOf(sheetContext).height * 0.82,
        child: Consumer(
          builder: (context, modalRef, _) {
            final roster =
                modalRef.watch(groupRosterProvider(widget.conversation.id));
            return roster.when(
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (_, __) => Center(
                child: OutlinedButton.icon(
                  onPressed: () => modalRef
                      .invalidate(groupRosterProvider(widget.conversation.id)),
                  icon: const Icon(Icons.refresh),
                  label: const Text('Retry member roster'),
                ),
              ),
              data: (value) => GroupRosterPanel(
                roster: value,
                onClose: () =>
                    Navigator.of(sheetContext, rootNavigator: true).pop(),
                onAdd: (userId) async {
                  try {
                    await modalRef
                        .read(chatRepositoryProvider)
                        .addGroupMember(widget.conversation.id, userId);
                    modalRef.invalidate(
                        groupRosterProvider(widget.conversation.id));
                  } catch (_) {
                    if (sheetContext.mounted) {
                      ScaffoldMessenger.of(sheetContext).showSnackBar(
                        const SnackBar(
                            content: Text('Student could not be added.')),
                      );
                    }
                  }
                },
                onRemove: (userId) async {
                  try {
                    await modalRef
                        .read(chatRepositoryProvider)
                        .removeGroupMember(widget.conversation.id, userId);
                    modalRef.invalidate(
                        groupRosterProvider(widget.conversation.id));
                  } catch (_) {
                    if (sheetContext.mounted) {
                      ScaffoldMessenger.of(sheetContext).showSnackBar(
                        const SnackBar(
                            content: Text('Student could not be removed.')),
                      );
                    }
                  }
                },
              ),
            );
          },
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final messages = ref.watch(liveMessagesProvider(widget.conversation.id));
    final connected = ref.watch(chatConnectionProvider).valueOrNull ?? true;
    final currentUserId = ref.watch(authControllerProvider).currentUser?.id;
    final live = ref.read(liveMessagesProvider(widget.conversation.id).notifier);

    return Scaffold(
      appBar: AppBar(
        title: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(widget.conversation.title),
            Text(
              widget.conversation.isGroup
                  ? 'Group conversation'
                  : 'Direct conversation',
              style: Theme.of(context).textTheme.labelSmall?.copyWith(
                    color: Theme.of(context)
                        .colorScheme
                        .onPrimary
                        .withValues(alpha: 0.78),
                  ),
            ),
          ],
        ),
        actions: [
          if (widget.conversation.canManageMembers)
            IconButton(
              onPressed: _showRoster,
              tooltip: 'Manage members',
              icon: const Icon(Icons.group_add_outlined),
            ),
        ],
      ),
      body: Column(
        children: [
          if (!connected)
            Material(
              color: Theme.of(context).colorScheme.surfaceContainerHighest,
              child: const Padding(
                padding: EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                child: Row(
                  children: [
                    SizedBox.square(
                      dimension: 16,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    ),
                    SizedBox(width: 10),
                    Expanded(child: Text('Reconnecting to live chat…')),
                  ],
                ),
              ),
            ),
          if (live.refreshError != null && messages.hasValue)
            Material(
              color: Theme.of(context).colorScheme.errorContainer,
              child: Padding(
                padding:
                    const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                child: Row(
                  children: [
                    const Expanded(
                      child:
                          Text('Could not refresh messages. Pull to retry.'),
                    ),
                    TextButton(
                      onPressed: () => live.refresh(),
                      child: const Text('Retry'),
                    ),
                  ],
                ),
              ),
            ),
          Expanded(
            child: messages.when(
              data: (items) => items.isEmpty
                  ? const Center(child: Text('No messages yet. Say hello.'))
                  : RefreshIndicator(
                      onRefresh: () => live.refresh(),
                      child: ListView.builder(
                        controller: _scrollController,
                        reverse: true,
                        physics: const AlwaysScrollableScrollPhysics(),
                        padding: const EdgeInsets.all(12),
                        itemCount: items.length,
                        itemBuilder: (context, index) {
                          final message = items[items.length - index - 1];
                          return _MessageBubble(
                            message: message,
                            isMine: message.senderId == currentUserId,
                            onEdit: message.senderId == currentUserId
                                ? () => _edit(message)
                                : null,
                          );
                        },
                      ),
                    ),
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (_, __) => Center(
                child: OutlinedButton.icon(
                  onPressed: () => live.refresh(),
                  icon: const Icon(Icons.refresh),
                  label: const Text('Retry messages'),
                ),
              ),
            ),
          ),
          const Divider(height: 1),
          ChatComposer(onSend: _send, isSending: _isSending),
        ],
      ),
    );
  }
}

class _MessageBubble extends StatelessWidget {
  const _MessageBubble({
    required this.message,
    required this.isMine,
    this.onEdit,
  });

  final ChatMessage message;
  final bool isMine;
  final VoidCallback? onEdit;

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    final bubble = Container(
      constraints: const BoxConstraints(maxWidth: 320),
      margin: const EdgeInsets.symmetric(vertical: 4),
      padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
      decoration: BoxDecoration(
        color: isMine ? colors.secondaryContainer : colors.surface,
        borderRadius: BorderRadius.only(
          topLeft: const Radius.circular(18),
          topRight: const Radius.circular(18),
          bottomLeft: Radius.circular(isMine ? 18 : 5),
          bottomRight: Radius.circular(isMine ? 5 : 18),
        ),
        border: Border.all(
          color: isMine ? colors.secondary : colors.outline,
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          if (!isMine)
            Text(message.senderDisplayName,
                style: Theme.of(context).textTheme.labelMedium?.copyWith(
                      color: colors.onSurface,
                    )),
          Text(
            message.body,
            style: TextStyle(
              color: isMine ? colors.onSecondaryContainer : colors.onSurface,
            ),
          ),
          if (message.editedAt != null)
            Text(
              'Edited',
              style: Theme.of(context).textTheme.labelSmall?.copyWith(
                    color: isMine
                        ? colors.onSecondaryContainer
                        : colors.onSurfaceVariant,
                  ),
            ),
        ],
      ),
    );

    return Align(
      alignment: isMine ? Alignment.centerRight : Alignment.centerLeft,
      child: onEdit == null
          ? bubble
          : GestureDetector(onLongPress: onEdit, child: bubble),
    );
  }
}
