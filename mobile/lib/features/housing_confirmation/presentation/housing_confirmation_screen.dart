import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/auth/staff_access.dart';
import 'package:findmyra_mobile/core/network/api_failure.dart';
import 'package:findmyra_mobile/features/housing_confirmation/data/housing_confirmation_models.dart';
import 'package:findmyra_mobile/features/housing_confirmation/data/housing_confirmation_providers.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

/// Pending self-reported housing awaiting RA/RD/owner confirmation.
class HousingConfirmationScreen extends ConsumerStatefulWidget {
  const HousingConfirmationScreen({super.key});

  @override
  ConsumerState<HousingConfirmationScreen> createState() =>
      _HousingConfirmationScreenState();
}

class _HousingConfirmationScreenState
    extends ConsumerState<HousingConfirmationScreen> {
  String? _busyUserId;

  void _toast(String message) {
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(message)));
  }

  Future<void> _run(
    PendingHousingConfirmation item,
    Future<void> Function() action,
    String successMessage,
  ) async {
    setState(() => _busyUserId = item.userId);
    try {
      await action();
      if (!mounted) return;
      _toast(successMessage);
    } catch (error) {
      if (!mounted) return;
      if (error is ApiFailure && error.isConflict) {
        _toast('This record changed while you were reviewing it. Refreshed.');
      } else {
        _toast(error is ApiFailure
            ? error.message
            : 'Something went wrong. Please try again.');
      }
    } finally {
      ref.invalidate(pendingHousingConfirmationsProvider);
      if (mounted) setState(() => _busyUserId = null);
    }
  }

  Future<void> _confirm(PendingHousingConfirmation item) async {
    String? sectionId;
    if (item.candidateSections.length == 1) {
      sectionId = item.candidateSections.single.sectionId;
    }
    final result = await showDialog<_ConfirmChoice>(
      context: context,
      builder: (_) => _ConfirmDialog(item: item),
    );
    if (result == null) return;
    sectionId = result.sectionId ?? sectionId;
    await _run(
      item,
      () => ref.read(housingConfirmationRepositoryProvider).confirm(
            userId: item.userId,
            expectedUpdatedAt: item.updatedAt,
            sectionId: sectionId,
          ),
      'Housing confirmed for ${item.displayName}.',
    );
  }

  Future<void> _reject(PendingHousingConfirmation item) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Reject housing?'),
        content: Text(
          '${item.displayName}’s self-reported housing will be rejected and '
          'they will be asked to update it.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('Reject'),
          ),
        ],
      ),
    );
    if (confirmed != true) return;
    await _run(
      item,
      () => ref.read(housingConfirmationRepositoryProvider).reject(
            userId: item.userId,
            expectedUpdatedAt: item.updatedAt,
          ),
      'Housing rejected for ${item.displayName}.',
    );
  }

  @override
  Widget build(BuildContext context) {
    final user = ref.watch(authControllerProvider).currentUser;
    if (!canConfirmHousing(user)) {
      return Scaffold(
        appBar: AppBar(title: const Text('Housing confirmations')),
        body: const Center(
          child: Padding(
            padding: EdgeInsets.all(24),
            child: Text('Housing confirmation is not available for your role.'),
          ),
        ),
      );
    }

    final pending = ref.watch(pendingHousingConfirmationsProvider);
    return Scaffold(
      appBar: AppBar(title: const Text('Housing confirmations')),
      body: pending.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (error, _) => Center(
          child: Padding(
            padding: const EdgeInsets.all(24),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(error is ApiFailure
                    ? error.message
                    : 'Could not load pending confirmations.'),
                const SizedBox(height: 12),
                FilledButton.icon(
                  onPressed: () =>
                      ref.invalidate(pendingHousingConfirmationsProvider),
                  icon: const Icon(Icons.refresh),
                  label: const Text('Try again'),
                ),
              ],
            ),
          ),
        ),
        data: (items) => RefreshIndicator(
          onRefresh: () async =>
              ref.refresh(pendingHousingConfirmationsProvider.future),
          child: ListView(
            padding: const EdgeInsets.fromLTRB(16, 16, 16, 32),
            children: [
              const PittInfoBanner(
                icon: Icons.fact_check_outlined,
                title: 'Confirm resident housing',
                body:
                    'Students report where they live. Confirm or reject within your assigned scope.',
              ),
              const SizedBox(height: 16),
              if (items.isEmpty)
                const Padding(
                  padding: EdgeInsets.all(32),
                  child: Center(child: Text('No housing confirmations pending.')),
                ),
              for (final item in items)
                _PendingCard(
                  item: item,
                  busy: _busyUserId == item.userId,
                  onConfirm: () => _confirm(item),
                  onReject: () => _reject(item),
                ),
            ],
          ),
        ),
      ),
    );
  }
}

class _PendingCard extends StatelessWidget {
  const _PendingCard({
    required this.item,
    required this.busy,
    required this.onConfirm,
    required this.onReject,
  });

  final PendingHousingConfirmation item;
  final bool busy;
  final VoidCallback onConfirm;
  final VoidCallback onReject;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Card(
      margin: const EdgeInsets.only(bottom: 12),
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(item.displayName, style: theme.textTheme.titleMedium),
            const SizedBox(height: 2),
            Text(item.email, style: theme.textTheme.bodySmall),
            const SizedBox(height: 10),
            Text('Reported: ${item.selfReportedHousing ?? 'Not provided'}'),
            const SizedBox(height: 4),
            Text(
              item.canConfirm
                  ? (item.isAmbiguous
                      ? '${item.candidateSections.length} possible sections — you will choose one.'
                      : 'Matches ${item.candidateSections.single.label}')
                  : 'No matching section found (${item.mappingStatus}).',
              style: theme.textTheme.bodySmall?.copyWith(
                color: theme.colorScheme.onSurfaceVariant,
              ),
            ),
            const SizedBox(height: 12),
            if (busy)
              const Center(child: CircularProgressIndicator())
            else
              Row(
                mainAxisAlignment: MainAxisAlignment.end,
                children: [
                  OutlinedButton(
                    onPressed: onReject,
                    child: const Text('Reject'),
                  ),
                  const SizedBox(width: 8),
                  FilledButton(
                    onPressed: item.canConfirm ? onConfirm : null,
                    child: const Text('Confirm'),
                  ),
                ],
              ),
          ],
        ),
      ),
    );
  }
}

class _ConfirmChoice {
  const _ConfirmChoice(this.sectionId);
  final String? sectionId;
}

class _ConfirmDialog extends StatefulWidget {
  const _ConfirmDialog({required this.item});

  final PendingHousingConfirmation item;

  @override
  State<_ConfirmDialog> createState() => _ConfirmDialogState();
}

class _ConfirmDialogState extends State<_ConfirmDialog> {
  String? _selected;

  @override
  Widget build(BuildContext context) {
    final item = widget.item;
    final ambiguous = item.isAmbiguous;
    return AlertDialog(
      title: Text(ambiguous ? 'Choose a section' : 'Confirm housing?'),
      content: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text(ambiguous
                ? '${item.displayName} reported “${item.selfReportedHousing ?? 'unknown'}”. Pick the correct section.'
                : 'Confirm ${item.displayName} in ${item.candidateSections.single.label}?'),
            if (ambiguous)
              RadioGroup<String>(
                groupValue: _selected,
                onChanged: (value) => setState(() => _selected = value),
                child: Column(
                  children: [
                    for (final section in item.candidateSections)
                      RadioListTile<String>(
                        contentPadding: EdgeInsets.zero,
                        value: section.sectionId,
                        title: Text(section.label),
                      ),
                  ],
                ),
              ),
          ],
        ),
      ),
      actions: [
        TextButton(
          onPressed: () => Navigator.of(context).pop(),
          child: const Text('Cancel'),
        ),
        FilledButton(
          onPressed: ambiguous && _selected == null
              ? null
              : () => Navigator.of(context).pop(_ConfirmChoice(_selected)),
          child: const Text('Confirm housing'),
        ),
      ],
    );
  }
}
