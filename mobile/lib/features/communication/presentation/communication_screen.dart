import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/features/communication/data/chat_models.dart';
import 'package:findmyra_mobile/features/communication/data/chat_providers.dart';
import 'package:findmyra_mobile/features/communication/presentation/communication_widgets.dart';
import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class CommunicationScreen extends ConsumerWidget {
  const CommunicationScreen({super.key});

  Future<void> _showCreateGroup(BuildContext context) async {
    final created = await showModalBottomSheet<ConversationSummary>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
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
      floatingActionButton: canCreateGroup
          ? FloatingActionButton.extended(
              onPressed: () => _showCreateGroup(context),
              icon: const Icon(Icons.group_add_outlined),
              label: const Text('New group'),
            )
          : null,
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

class ConversationThreadScreen extends ConsumerStatefulWidget {
  const ConversationThreadScreen({super.key, required this.conversation});

  final ConversationSummary conversation;

  @override
  ConsumerState<ConversationThreadScreen> createState() =>
      _ConversationThreadScreenState();
}

class _ConversationThreadScreenState
    extends ConsumerState<ConversationThreadScreen> {
  bool _isSending = false;

  Future<void> _send(String body) async {
    setState(() => _isSending = true);
    try {
      await ref
          .read(chatRepositoryProvider)
          .sendMessage(widget.conversation.id, body);
      ref.invalidate(messagesProvider(widget.conversation.id));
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
    final messages = ref.watch(messagesProvider(widget.conversation.id));
    final currentUserId = ref.watch(authControllerProvider).currentUser?.id;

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
          Expanded(
            child: messages.when(
              data: (items) => items.isEmpty
                  ? const Center(child: Text('No messages yet. Say hello.'))
                  : RefreshIndicator(
                      onRefresh: () => ref.refresh(
                          messagesProvider(widget.conversation.id).future),
                      child: ListView.builder(
                        reverse: true,
                        padding: const EdgeInsets.all(12),
                        itemCount: items.length,
                        itemBuilder: (context, index) {
                          final message = items[items.length - index - 1];
                          return _MessageBubble(
                            message: message,
                            isMine: message.senderId == currentUserId,
                          );
                        },
                      ),
                    ),
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (_, __) => Center(
                child: OutlinedButton.icon(
                  onPressed: () =>
                      ref.invalidate(messagesProvider(widget.conversation.id)),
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
  const _MessageBubble({required this.message, required this.isMine});

  final ChatMessage message;
  final bool isMine;

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    return Align(
      alignment: isMine ? Alignment.centerRight : Alignment.centerLeft,
      child: Container(
        constraints: const BoxConstraints(maxWidth: 320),
        margin: const EdgeInsets.symmetric(vertical: 4),
        padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 10),
        decoration: BoxDecoration(
          color: isMine ? PittColors.paleGold : colors.surface,
          borderRadius: BorderRadius.only(
            topLeft: const Radius.circular(18),
            topRight: const Radius.circular(18),
            bottomLeft: Radius.circular(isMine ? 18 : 5),
            bottomRight: Radius.circular(isMine ? 5 : 18),
          ),
          border: Border.all(
            color: isMine ? PittColors.gold : colors.outline,
          ),
        ),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            if (!isMine)
              Text(message.senderDisplayName,
                  style: Theme.of(context).textTheme.labelMedium),
            Text(message.body),
          ],
        ),
      ),
    );
  }
}
