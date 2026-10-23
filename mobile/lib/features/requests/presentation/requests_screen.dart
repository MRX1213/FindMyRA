import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/auth/staff_access.dart';
import 'package:findmyra_mobile/features/admin/presentation/owner_users_screen.dart';
import 'package:findmyra_mobile/features/housing_confirmation/presentation/housing_confirmation_screen.dart';
import 'package:findmyra_mobile/features/admin/presentation/student_account_provisioning_screen.dart';
import 'package:findmyra_mobile/features/admin/presentation/housing_admin_widgets.dart';
import 'package:findmyra_mobile/features/requests/data/request_models.dart';
import 'package:findmyra_mobile/features/requests/data/request_providers.dart';
import 'package:findmyra_mobile/features/requests/data/request_repository.dart';
import 'package:findmyra_mobile/features/requests/data/task_providers.dart';
import 'package:findmyra_mobile/features/requests/presentation/request_widgets.dart';
import 'package:findmyra_mobile/features/requests/presentation/student_home_screen.dart';
import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class RequestsScreen extends ConsumerWidget {
  const RequestsScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(authControllerProvider).currentUser;
    final role = user?.role ?? 'Unknown';

    return Scaffold(
      body: role == 'Student'
          ? const StudentHomeScreen()
          : role == 'RA'
              ? const _RaTasksScreen()
              : _StaffRequestDashboard(
                  role: role,
                  displayName: user?.displayName ?? 'Staff',
                  isOwner: canManageUsers(user),
                  canConfirmHousing: canConfirmHousing(user),
                  ref: ref),
    );
  }
}

class _RaTasksScreen extends ConsumerWidget {
  const _RaTasksScreen();

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final tasks = ref.watch(assignedTasksProvider);
    return tasks.when(
      loading: () => const Center(child: CircularProgressIndicator()),
      error: (_, __) => _LoadError(
        message: 'RD tasks could not be loaded.',
        onRetry: () => ref.invalidate(assignedTasksProvider),
      ),
      data: (items) => RaTasksDashboard(
        studentRequests: _RequestActivity(ref: ref, canFulfill: true),
        tasks: items,
        onComplete: (taskId) async {
          await ref.read(taskRepositoryProvider).complete(taskId);
          ref.invalidate(assignedTasksProvider);
        },
      ),
    );
  }
}

class _SupplyTab extends ConsumerStatefulWidget {
  const _SupplyTab();

  @override
  ConsumerState<_SupplyTab> createState() => _SupplyTabState();
}

class _SupplyTabState extends ConsumerState<_SupplyTab> {
  bool _isSubmitting = false;
  int _formGeneration = 0;

  @override
  Widget build(BuildContext context) {
    final catalog = ref.watch(supplyCatalogProvider);
    return catalog.when(
      data: (items) => items.isEmpty
          ? const Center(
              child: Text('No supply items are currently available.'))
          : SupplyRequestForm(
              key: ValueKey(_formGeneration),
              items: items,
              isSubmitting: _isSubmitting,
              onSubmit: (draft) async {
                setState(() => _isSubmitting = true);
                try {
                  await ref
                      .read(requestRepositoryProvider)
                      .submitSupplyRequest(draft);
                  ref.invalidate(supplyRequestsProvider);
                  if (mounted) {
                    setState(() => _formGeneration++);
                    ScaffoldMessenger.of(this.context).showSnackBar(
                      const SnackBar(
                          content: Text('Request submitted to your RA.')),
                    );
                  }
                } catch (error) {
                  if (mounted) {
                    final message = error is SupplyRequestSubmissionException
                        ? error.message
                        : 'Could not submit the request. Please try again.';
                    ScaffoldMessenger.of(this.context).showSnackBar(
                      SnackBar(content: Text(message)),
                    );
                  }
                } finally {
                  if (mounted) setState(() => _isSubmitting = false);
                }
              },
            ),
      loading: () => const Center(child: CircularProgressIndicator()),
      error: (_, __) => _LoadError(
        message: 'The supply catalog is unavailable.',
        onRetry: () => ref.invalidate(supplyCatalogProvider),
      ),
    );
  }
}

class _RequestActivity extends StatelessWidget {
  const _RequestActivity({
    required this.ref,
    this.emptyMessage = 'No requests yet. Your submissions will appear here.',
    this.canFulfill = false,
  });

  final WidgetRef ref;
  final String emptyMessage;
  final bool canFulfill;

  @override
  Widget build(BuildContext context) {
    final requests = ref.watch(supplyRequestsProvider);
    return requests.when(
      data: (items) {
        if (items.isEmpty) {
          return Center(child: Text(emptyMessage));
        }
        return RefreshIndicator(
          onRefresh: () => ref.refresh(supplyRequestsProvider.future),
          child: ListView.separated(
            padding: const EdgeInsets.all(16),
            itemCount: items.length,
            separatorBuilder: (_, __) => const SizedBox(height: 8),
            itemBuilder: (context, index) => _RequestCard(
              request: items[index],
              onOpen: () => _openRequest(context, items[index]),
            ),
          ),
        );
      },
      loading: () => const Center(child: CircularProgressIndicator()),
      error: (_, __) => _LoadError(
        message: 'Request activity could not be loaded.',
        onRetry: () => ref.invalidate(supplyRequestsProvider),
      ),
    );
  }

  Future<void> _openRequest(
      BuildContext context, SupplyRequestSummary request) async {
    final fulfilled = await Navigator.of(context).push<bool>(
      MaterialPageRoute(
        builder: (context) => Scaffold(
          appBar: AppBar(title: const Text('Request details')),
          body: SupplyRequestDetailSheet(
            request: request,
            canFulfill: canFulfill,
            onFulfill: canFulfill
                ? () => ref
                    .read(requestRepositoryProvider)
                    .fulfillSupplyRequest(request.id)
                : null,
          ),
        ),
      ),
    );

    if (fulfilled == true) {
      ref.invalidate(supplyRequestsProvider);
      if (context.mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('Request marked as fulfilled.')),
        );
      }
    }
  }
}

class _RequestCard extends StatelessWidget {
  const _RequestCard({required this.request, required this.onOpen});

  final SupplyRequestSummary request;
  final VoidCallback onOpen;

  @override
  Widget build(BuildContext context) {
    final itemText = request.items.isEmpty
        ? 'Supply request'
        : request.items
            .map((item) => '${item.quantity}× ${item.name}')
            .join(' • ');
    return Semantics(
      button: true,
      label: 'Open request: $itemText',
      child: Card(
        clipBehavior: Clip.antiAlias,
        child: InkWell(
          onTap: onOpen,
          child: Padding(
            padding: const EdgeInsets.all(16),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  width: 48,
                  height: 48,
                  decoration: BoxDecoration(
                    color: PittColors.paleBlue,
                    borderRadius: BorderRadius.circular(15),
                  ),
                  child: const Icon(Icons.inventory_2_outlined,
                      color: PittColors.deepNavy),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(itemText,
                          style: Theme.of(context).textTheme.titleMedium),
                      const SizedBox(height: 5),
                      Text(
                        request.notes?.isNotEmpty == true
                            ? request.notes!
                            : 'Submitted for RA review',
                        style: Theme.of(context).textTheme.bodySmall?.copyWith(
                              color: Theme.of(context)
                                  .colorScheme
                                  .onSurfaceVariant,
                            ),
                      ),
                    ],
                  ),
                ),
                const SizedBox(width: 10),
                Column(
                  children: [
                    PittStatusPill(label: request.status),
                    const SizedBox(height: 8),
                    const Icon(Icons.chevron_right, color: PittColors.deepNavy),
                  ],
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

class _StaffRequestDashboard extends StatelessWidget {
  const _StaffRequestDashboard({
    required this.role,
    required this.displayName,
    required this.isOwner,
    required this.canConfirmHousing,
    required this.ref,
  });

  final String role;
  final String displayName;
  final bool isOwner;
  final bool canConfirmHousing;
  final WidgetRef ref;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        PittHeroHeader(
          eyebrow: 'Pitt Housing Staff',
          title: '$role request queue',
          subtitle: 'Signed in as $displayName',
          trailing: const PittBrandMark(compact: true),
          padding: const EdgeInsets.fromLTRB(20, 18, 20, 20),
        ),
        const Padding(
          padding: EdgeInsets.fromLTRB(16, 16, 16, 4),
          child: PittInfoBanner(
            icon: Icons.assignment_turned_in_outlined,
            title: 'Assignment-based oversight',
            body:
                'Only requests permitted by your active housing relationships appear here.',
            gold: true,
          ),
        ),
        if (isOwner)
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 12, 16, 0),
            child: Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [
                OutlinedButton.icon(
                  onPressed: () => Navigator.of(context).push(
                    MaterialPageRoute(
                      builder: (_) => const OwnerUsersScreen(),
                    ),
                  ),
                  icon: const Icon(Icons.manage_accounts_outlined),
                  label: const Text('Manage users'),
                ),
                HousingAdminAccountAction(
                  onPressed: () => Navigator.of(context).push(
                    MaterialPageRoute(
                      builder: (_) => const StudentAccountProvisioningScreen(),
                    ),
                  ),
                ),
              ],
            ),
          ),
        if (canConfirmHousing)
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 8, 16, 0),
            child: OutlinedButton.icon(
              onPressed: () => Navigator.of(context).push(
                MaterialPageRoute(
                  builder: (_) => const HousingConfirmationScreen(),
                ),
              ),
              icon: const Icon(Icons.fact_check_outlined),
              label: const Text('Housing confirmations'),
            ),
          ),
        Expanded(
          child: _RequestActivity(
            ref: ref,
            canFulfill: role == 'RA',
            emptyMessage:
                'No requests are currently visible in your assignment scope.',
          ),
        ),
      ],
    );
  }
}

class _LoadError extends StatelessWidget {
  const _LoadError({required this.message, required this.onRetry});

  final String message;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(24),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Icon(Icons.cloud_off_outlined, size: 42),
            const SizedBox(height: 12),
            Text(message, textAlign: TextAlign.center),
            const SizedBox(height: 12),
            OutlinedButton.icon(
                onPressed: onRetry,
                icon: const Icon(Icons.refresh),
                label: const Text('Try again')),
          ],
        ),
      ),
    );
  }
}
