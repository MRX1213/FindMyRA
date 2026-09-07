import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/features/requests/data/request_models.dart';
import 'package:findmyra_mobile/features/requests/data/request_providers.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class StudentActivityScreen extends ConsumerWidget {
  const StudentActivityScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) => const Scaffold(
        body: Column(
          children: [
            _ActivityHeader(),
            Expanded(child: StudentActivitySection()),
          ],
        ),
      );
}

class StudentActivitySection extends ConsumerWidget {
  const StudentActivitySection({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final requests = ref.watch(supplyRequestsProvider);
    return requests.when(
      loading: () => const Column(
        children: [
          Expanded(child: Center(child: CircularProgressIndicator())),
        ],
      ),
      error: (_, __) => Column(
        children: [
          Expanded(
            child: Center(
              child: OutlinedButton.icon(
                onPressed: () => ref.invalidate(supplyRequestsProvider),
                icon: const Icon(Icons.refresh),
                label: const Text('Retry requests'),
              ),
            ),
          ),
        ],
      ),
      data: (items) => DefaultTabController(
        length: 2,
        child: Column(
          children: [
            const TabBar(
              tabs: [Tab(text: 'Active'), Tab(text: 'History')],
            ),
            Expanded(
              child: TabBarView(
                children: [
                  _RequestList(
                    requests: items
                        .where((item) => !_isHistory(item.status))
                        .toList(),
                    emptyMessage: 'No active requests yet.',
                    onRefresh: () => ref.refresh(supplyRequestsProvider.future),
                  ),
                  _RequestList(
                    requests:
                        items.where((item) => _isHistory(item.status)).toList(),
                    emptyMessage: 'No request history yet.',
                    onRefresh: () => ref.refresh(supplyRequestsProvider.future),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }

  static bool _isHistory(String status) =>
      status == 'Completed' || status == 'Rejected' || status == 'Cancelled';
}

class _ActivityHeader extends StatelessWidget {
  const _ActivityHeader();

  @override
  Widget build(BuildContext context) {
    return const PittHeroHeader(
      eyebrow: '',
      title: 'Activity',
      subtitle: 'Track your supply and equipment requests',
      trailing: PittBrandMark(compact: true),
      padding: EdgeInsets.fromLTRB(20, 24, 20, 20),
    );
  }
}

class _RequestList extends StatelessWidget {
  const _RequestList({
    required this.requests,
    required this.emptyMessage,
    required this.onRefresh,
  });

  final List<SupplyRequestSummary> requests;
  final String emptyMessage;
  final Future<void> Function() onRefresh;

  @override
  Widget build(BuildContext context) {
    if (requests.isEmpty) return Center(child: Text(emptyMessage));
    return RefreshIndicator(
      onRefresh: onRefresh,
      child: ListView.separated(
        padding: const EdgeInsets.fromLTRB(16, 16, 16, 24),
        itemCount: requests.length + 1,
        separatorBuilder: (_, __) => const SizedBox(height: 10),
        itemBuilder: (context, index) {
          if (index == requests.length) {
            return const PittInfoBanner(
              icon: Icons.notifications_none,
              title: 'Request updates',
              body: 'You will be notified when your request is ready.',
              gold: true,
            );
          }
          return _ActivityCard(request: requests[index]);
        },
      ),
    );
  }
}

class _ActivityCard extends StatelessWidget {
  const _ActivityCard({required this.request});

  final SupplyRequestSummary request;

  @override
  Widget build(BuildContext context) {
    final title =
        request.items.isEmpty ? 'Supply Request' : request.items.first.name;
    final quantity =
        request.items.fold<int>(0, (sum, item) => sum + item.quantity);
    final icon = title.toLowerCase().contains('trash')
        ? Icons.delete_outline
        : title.toLowerCase().contains('vacuum')
            ? Icons.cleaning_services_outlined
            : Icons.inventory_2_outlined;
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Row(
          children: [
            Container(
              width: 52,
              height: 52,
              decoration: BoxDecoration(
                color: PittColors.paleBlue,
                borderRadius: BorderRadius.circular(16),
              ),
              child: Icon(icon, color: PittColors.deepNavy, size: 28),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(title, style: Theme.of(context).textTheme.titleMedium),
                  const SizedBox(height: 4),
                  Text('$quantity ${quantity == 1 ? 'item' : 'items'}',
                      style: Theme.of(context).textTheme.bodySmall),
                  const SizedBox(height: 4),
                  Text('Requested ${_date(request.createdAt)}',
                      style: Theme.of(context).textTheme.bodySmall),
                ],
              ),
            ),
            PittStatusPill(label: request.status),
          ],
        ),
      ),
    );
  }

  String _date(DateTime date) => '${date.month}/${date.day}';
}
