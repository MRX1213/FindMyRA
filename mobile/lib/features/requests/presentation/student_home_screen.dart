import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:findmyra_mobile/features/requests/data/request_models.dart';
import 'package:findmyra_mobile/features/requests/data/request_providers.dart';
import 'package:findmyra_mobile/features/requests/data/request_repository.dart';
import 'package:findmyra_mobile/features/requests/presentation/request_widgets.dart';
import 'package:findmyra_mobile/features/requests/presentation/student_activity_screen.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class StudentHomeScreen extends ConsumerWidget {
  const StudentHomeScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(authControllerProvider).currentUser;
    final housing = user?.currentHousingAssignment;
    final displayName =
        (user?.displayName ?? 'Panther').replaceFirst('Dev ', '');
    final catalog = ref.watch(supplyCatalogProvider);

    return DefaultTabController(
      length: 2,
      child: Scaffold(
        body: Column(
          children: [
            _StudentHeader(displayName: displayName, housing: housing),
            const TabBar(
              tabs: [
                Tab(text: 'Request'),
                Tab(text: 'Activity'),
              ],
            ),
            Expanded(
              child: TabBarView(
                children: [
                  catalog.when(
                    loading: () => const Center(
                      child: CircularProgressIndicator(),
                    ),
                    error: (_, __) => Center(
                      child: OutlinedButton.icon(
                        onPressed: () => ref.invalidate(supplyCatalogProvider),
                        icon: const Icon(Icons.refresh),
                        label: const Text('Retry supplies'),
                      ),
                    ),
                    data: (items) => StudentRequestSection(
                      items: items,
                      onOpenSupplyRequest: (catalog) =>
                          _openSupplyRequest(context, catalog),
                      onOpenItem: (item, catalog) =>
                          _openItem(context, item, catalog),
                    ),
                  ),
                  const StudentActivitySection(),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }

  Future<void> _openItem(
      BuildContext context, SupplyItem item, List<SupplyItem> catalog) async {
    if (item.name.toLowerCase().contains('vacuum')) {
      await Navigator.of(context).push<void>(
        MaterialPageRoute(
          builder: (_) => Scaffold(
            appBar: AppBar(title: Text(item.name)),
            body: const VacuumRequestPanel(),
          ),
        ),
      );
      return;
    }

    await _openSupplyRequest(context, catalog);
  }

  Future<void> _openSupplyRequest(
      BuildContext context, List<SupplyItem> catalog) async {
    final items = catalog
        .where((item) => !item.name.toLowerCase().contains('vacuum'))
        .toList();
    await Navigator.of(context).push<void>(
      MaterialPageRoute(
        builder: (_) => StudentSupplyRequestPage(items: items),
      ),
    );
  }
}

class StudentRequestSection extends StatelessWidget {
  const StudentRequestSection({
    super.key,
    required this.items,
    required this.onOpenSupplyRequest,
    required this.onOpenItem,
  });

  final List<SupplyItem> items;
  final ValueChanged<List<SupplyItem>> onOpenSupplyRequest;
  final void Function(SupplyItem item, List<SupplyItem> catalog) onOpenItem;

  @override
  Widget build(BuildContext context) {
    final supplyItems = items
        .where((item) => !item.name.toLowerCase().contains('vacuum'))
        .toList();
    final vacuumItems = items
        .where((item) => item.name.toLowerCase().contains('vacuum'))
        .toList();
    final hasSupplyCard = supplyItems.isNotEmpty;

    return CustomScrollView(
      slivers: [
        const SliverToBoxAdapter(
          child: Padding(
            padding: EdgeInsets.fromLTRB(20, 24, 20, 10),
            child: Text(
              'Request Supplies',
              style: TextStyle(fontSize: 21, fontWeight: FontWeight.w700),
            ),
          ),
        ),
        SliverPadding(
          padding: const EdgeInsets.fromLTRB(16, 0, 16, 24),
          sliver: SliverList.separated(
            itemCount: (hasSupplyCard ? 1 : 0) + vacuumItems.length + 1,
            separatorBuilder: (_, __) => const SizedBox(height: 12),
            itemBuilder: (context, index) {
              final cardCount = (hasSupplyCard ? 1 : 0) + vacuumItems.length;
              if (index == cardCount) {
                return const PittInfoBanner(
                  icon: Icons.notifications_none,
                  title: 'Need something else?',
                  body: 'Contact your RA directly for help.',
                  gold: true,
                );
              }
              if (hasSupplyCard && index == 0) {
                return _SupplyMenuCard(
                  title: 'Request Supplies',
                  description: 'Trash bags, toilet paper, and more',
                  icon: Icons.inventory_2_outlined,
                  onTap: () => onOpenSupplyRequest(supplyItems),
                );
              }
              final item = vacuumItems[index - (hasSupplyCard ? 1 : 0)];
              return _SupplyMenuCard(
                item: item,
                onTap: () => onOpenItem(item, items),
              );
            },
          ),
        ),
      ],
    );
  }
}

class _StudentHeader extends StatelessWidget {
  const _StudentHeader({required this.displayName, required this.housing});

  final String displayName;
  final HousingAssignmentSummary? housing;

  @override
  Widget build(BuildContext context) {
    return PittHeroHeader(
      eyebrow: '',
      title: 'Hello, $displayName!',
      subtitle: housing == null
          ? 'What do you need today?'
          : 'What do you need today?\n${housing!.sectionName} • ${housing!.residenceHallName}',
      trailing: const PittBrandMark(compact: true),
      padding: const EdgeInsets.fromLTRB(20, 24, 20, 24),
    );
  }
}

class _SupplyMenuCard extends StatelessWidget {
  const _SupplyMenuCard({
    this.item,
    this.title,
    this.description,
    this.icon,
    required this.onTap,
  });

  final SupplyItem? item;
  final String? title;
  final String? description;
  final IconData? icon;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final itemName = item?.name ?? '';
    final name = title ?? itemName;
    final subtitle = description ??
        (itemName.contains('Vacuum')
            ? 'Request to borrow'
            : 'Request supplies');
    final cardIcon = icon ?? Icons.cleaning_services_outlined;

    return Card(
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Row(
            children: [
              Container(
                width: 54,
                height: 54,
                decoration: BoxDecoration(
                  color: Theme.of(context).colorScheme.surfaceContainerHighest,
                  borderRadius: BorderRadius.circular(16),
                ),
                child: Icon(cardIcon, size: 30),
              ),
              const SizedBox(width: 14),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(name, style: Theme.of(context).textTheme.titleMedium),
                    const SizedBox(height: 4),
                    Text(subtitle,
                        style: Theme.of(context).textTheme.bodySmall),
                  ],
                ),
              ),
              const Icon(Icons.chevron_right),
            ],
          ),
        ),
      ),
    );
  }
}

class StudentSupplyRequestPage extends ConsumerStatefulWidget {
  const StudentSupplyRequestPage({super.key, required this.items});

  final List<SupplyItem> items;

  @override
  ConsumerState<StudentSupplyRequestPage> createState() =>
      _StudentSupplyRequestPageState();
}

class _StudentSupplyRequestPageState
    extends ConsumerState<StudentSupplyRequestPage> {
  bool _submitting = false;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('Request supplies')),
      body: SupplyRequestForm(
        items: widget.items,
        isSubmitting: _submitting,
        onSubmit: (draft) async {
          final messenger = ScaffoldMessenger.of(context);
          setState(() => _submitting = true);
          try {
            await ref
                .read(requestRepositoryProvider)
                .submitSupplyRequest(draft);
            ref.invalidate(supplyRequestsProvider);
            if (mounted) {
              Navigator.of(this.context).pop();
              messenger.showSnackBar(const SnackBar(
                content: Text('Request submitted to your RA.'),
              ));
            }
          } on SupplyRequestSubmissionException catch (error) {
            if (mounted) {
              messenger.showSnackBar(SnackBar(content: Text(error.message)));
            }
          } catch (_) {
            if (mounted) {
              messenger.showSnackBar(const SnackBar(
                content:
                    Text('Could not submit the request. Please try again.'),
              ));
            }
          } finally {
            if (mounted) setState(() => _submitting = false);
          }
        },
      ),
    );
  }
}
