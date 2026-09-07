import 'package:findmyra_mobile/features/requests/data/request_models.dart';
import 'package:findmyra_mobile/features/requests/data/task_models.dart';
import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

class StudentRequestsDashboard extends StatelessWidget {
  const StudentRequestsDashboard({
    super.key,
    required this.supplyContent,
    required this.vacuumContent,
    required this.activityContent,
    this.displayName = 'Panther',
    this.contextLine = 'What can we help with today?',
  });

  final Widget supplyContent;
  final Widget vacuumContent;
  final Widget activityContent;
  final String displayName;
  final String contextLine;

  @override
  Widget build(BuildContext context) {
    return DefaultTabController(
      length: 3,
      child: Column(
        children: [
          PittHeroHeader(
            eyebrow: 'Pitt Residence Life',
            title: 'Hello, $displayName!',
            subtitle: contextLine,
            trailing: const PittBrandMark(compact: true),
            padding: const EdgeInsets.fromLTRB(20, 18, 20, 20),
          ),
          Material(
            color: Theme.of(context).colorScheme.surface,
            child: const Padding(
              padding: EdgeInsets.symmetric(horizontal: 8),
              child: TabBar(
                tabs: [
                  Tab(icon: Icon(Icons.inventory_2_outlined), text: 'Supplies'),
                  Tab(
                      icon: Icon(Icons.cleaning_services_outlined),
                      text: 'Vacuum'),
                  Tab(icon: Icon(Icons.history), text: 'Activity'),
                ],
              ),
            ),
          ),
          Expanded(
            child: TabBarView(
              children: [supplyContent, vacuumContent, activityContent],
            ),
          ),
        ],
      ),
    );
  }
}

class RaTasksDashboard extends StatefulWidget {
  const RaTasksDashboard({
    super.key,
    required this.studentRequests,
    required this.tasks,
    required this.onComplete,
  });

  final Widget studentRequests;
  final List<RdTaskSummary> tasks;
  final Future<void> Function(String taskId) onComplete;

  @override
  State<RaTasksDashboard> createState() => _RaTasksDashboardState();
}

class _RaTasksDashboardState extends State<RaTasksDashboard> {
  late List<RdTaskSummary> _tasks = List.of(widget.tasks);
  String? _completingTaskId;

  @override
  void didUpdateWidget(covariant RaTasksDashboard oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.tasks != widget.tasks) _tasks = List.of(widget.tasks);
  }

  Future<void> _complete(RdTaskSummary task) async {
    if (_completingTaskId != null || task.status == 'Completed') return;
    setState(() => _completingTaskId = task.id);
    try {
      await widget.onComplete(task.id);
      if (mounted) {
        setState(() {
          _tasks = [
            for (final item in _tasks)
              item.id == task.id
                  ? item.copyWith(
                      status: 'Completed', completedAt: DateTime.now())
                  : item,
          ];
        });
      }
    } finally {
      if (mounted) setState(() => _completingTaskId = null);
    }
  }

  @override
  Widget build(BuildContext context) {
    return DefaultTabController(
      length: 2,
      child: Column(
        children: [
          const PittHeroHeader(
            eyebrow: 'Pitt Housing Staff',
            title: 'Tasks',
            subtitle: 'Student requests and RD follow-up tasks',
            trailing: PittBrandMark(compact: true),
            padding: EdgeInsets.fromLTRB(20, 18, 20, 20),
          ),
          const TabBar(
            tabs: [Tab(text: 'Student Requests'), Tab(text: 'RD Tasks')],
          ),
          Expanded(
            child: TabBarView(
              children: [
                widget.studentRequests,
                _TaskList(
                  tasks: _tasks,
                  completingTaskId: _completingTaskId,
                  onComplete: _complete,
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _TaskList extends StatelessWidget {
  const _TaskList({
    required this.tasks,
    required this.completingTaskId,
    required this.onComplete,
  });

  final List<RdTaskSummary> tasks;
  final String? completingTaskId;
  final Future<void> Function(RdTaskSummary task) onComplete;

  @override
  Widget build(BuildContext context) {
    if (tasks.isEmpty) {
      return const Center(child: Text('No RD tasks are assigned to you.'));
    }
    return ListView.separated(
      padding: const EdgeInsets.all(16),
      itemCount: tasks.length,
      separatorBuilder: (_, __) => const SizedBox(height: 10),
      itemBuilder: (context, index) {
        final task = tasks[index];
        final completed = task.status == 'Completed';
        final isCompleting = completingTaskId == task.id;
        return Card(
          child: Padding(
            padding: const EdgeInsets.all(16),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    Expanded(
                      child: Text(task.title,
                          style: Theme.of(context).textTheme.titleMedium),
                    ),
                    PittStatusPill(label: task.status),
                  ],
                ),
                if (task.description.isNotEmpty) ...[
                  const SizedBox(height: 8),
                  Text(task.description),
                ],
                const SizedBox(height: 12),
                Row(
                  children: [
                    Expanded(
                      child: Text(
                        task.dueAt == null
                            ? '${task.priority} priority'
                            : '${task.priority} priority • Due ${task.dueAt!.month}/${task.dueAt!.day}',
                        style: Theme.of(context).textTheme.bodySmall,
                      ),
                    ),
                    if (!completed)
                      FilledButton.tonalIcon(
                        onPressed: isCompleting ? null : () => onComplete(task),
                        icon: isCompleting
                            ? const SizedBox.square(
                                dimension: 16,
                                child:
                                    CircularProgressIndicator(strokeWidth: 2),
                              )
                            : const Icon(Icons.check),
                        label: const Text('Complete'),
                      ),
                  ],
                ),
              ],
            ),
          ),
        );
      },
    );
  }
}

class SupplyRequestDetailSheet extends StatefulWidget {
  const SupplyRequestDetailSheet({
    super.key,
    required this.request,
    required this.canFulfill,
    this.onFulfill,
  });

  final SupplyRequestSummary request;
  final bool canFulfill;
  final Future<void> Function()? onFulfill;

  @override
  State<SupplyRequestDetailSheet> createState() =>
      _SupplyRequestDetailSheetState();
}

class _SupplyRequestDetailSheetState extends State<SupplyRequestDetailSheet> {
  bool _isFulfilling = false;

  bool get _canMarkFulfilled =>
      widget.canFulfill &&
      widget.request.status != 'Completed' &&
      widget.request.status != 'Cancelled' &&
      widget.request.status != 'Rejected' &&
      widget.onFulfill != null;

  Future<void> _fulfill() async {
    setState(() => _isFulfilling = true);
    try {
      await widget.onFulfill!();
      if (mounted) Navigator.of(context).pop(true);
    } catch (_) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(
            content:
                Text('Could not mark the request as fulfilled. Try again.'),
          ),
        );
      }
    } finally {
      if (mounted) setState(() => _isFulfilling = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final request = widget.request;
    return SafeArea(
      child: ListView(
        padding: const EdgeInsets.all(20),
        children: [
          Row(
            children: [
              Expanded(
                child: Text('Request details',
                    style: Theme.of(context).textTheme.headlineSmall),
              ),
              PittStatusPill(label: request.status),
            ],
          ),
          const SizedBox(height: 20),
          Text('Requested supplies',
              style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 10),
          Card(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  for (final item in request.items)
                    Padding(
                      padding: const EdgeInsets.only(bottom: 8),
                      child: Text('${item.quantity}× ${item.name}'),
                    ),
                  if (request.items.isEmpty)
                    const Text('No supply items were included.'),
                ],
              ),
            ),
          ),
          if (request.notes?.isNotEmpty == true) ...[
            const SizedBox(height: 20),
            Text('Student note',
                style: Theme.of(context).textTheme.titleMedium),
            const SizedBox(height: 10),
            Card(
              child: Padding(
                padding: const EdgeInsets.all(16),
                child: Text(request.notes!),
              ),
            ),
          ],
          const SizedBox(height: 24),
          if (_canMarkFulfilled)
            FilledButton.icon(
              onPressed: _isFulfilling ? null : _fulfill,
              icon: _isFulfilling
                  ? const SizedBox.square(
                      dimension: 18,
                      child: CircularProgressIndicator(strokeWidth: 2),
                    )
                  : const Icon(Icons.task_alt_outlined),
              label: const Text('Mark as fulfilled'),
            ),
        ],
      ),
    );
  }
}

class SupplyRequestForm extends StatefulWidget {
  const SupplyRequestForm({
    super.key,
    required this.items,
    required this.onSubmit,
    this.isSubmitting = false,
  });

  final List<SupplyItem> items;
  final Future<void> Function(SupplyRequestDraft draft) onSubmit;
  final bool isSubmitting;

  @override
  State<SupplyRequestForm> createState() => _SupplyRequestFormState();
}

class _SupplyRequestFormState extends State<SupplyRequestForm> {
  late final Map<String, int> _quantities = {
    for (final item in widget.items) item.id: 0,
  };
  final _notesController = TextEditingController();

  @override
  void dispose() {
    _notesController.dispose();
    super.dispose();
  }

  void _change(SupplyItem item, int delta) {
    setState(() {
      final current = _quantities[item.id] ?? 0;
      _quantities[item.id] = (current + delta).clamp(0, item.maximumQuantity);
    });
  }

  Future<void> _submit() async {
    if (!_quantities.values.any((quantity) => quantity > 0)) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Choose at least one supply item.')),
      );
      return;
    }
    await widget.onSubmit(
      SupplyRequestDraft(
        quantities: Map.unmodifiable(_quantities),
        notes: _notesController.text,
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final hasSelection = _quantities.values.any((quantity) => quantity > 0);
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        const PittSectionHeader(
          title: 'Request supplies',
          subtitle: 'Choose what you need and send one request to your RA.',
        ),
        const SizedBox(height: 12),
        const PittInfoBanner(
          icon: Icons.schedule_outlined,
          title: 'Request limits',
          body: '1 request per UTC day • 2 per ISO week',
          gold: true,
        ),
        const SizedBox(height: 14),
        for (final item in widget.items)
          Padding(
            padding: const EdgeInsets.only(bottom: 12),
            child: Card(
              child: Padding(
                padding: const EdgeInsets.all(14),
                child: Row(
                  children: [
                    Container(
                      width: 52,
                      height: 52,
                      decoration: BoxDecoration(
                        color: item.name.contains('Toilet')
                            ? PittColors.paleBlue
                            : PittColors.paleGold,
                        borderRadius: BorderRadius.circular(16),
                      ),
                      child: Icon(
                        item.name.contains('Toilet')
                            ? Icons.receipt_long_outlined
                            : Icons.delete_outline,
                        color: PittColors.deepNavy,
                      ),
                    ),
                    const SizedBox(width: 12),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(item.name,
                              style: Theme.of(context).textTheme.titleMedium),
                          if (item.description.isNotEmpty) ...[
                            const SizedBox(height: 3),
                            Text(
                              item.description,
                              style: Theme.of(context)
                                  .textTheme
                                  .bodySmall
                                  ?.copyWith(
                                    color: Theme.of(context)
                                        .colorScheme
                                        .onSurfaceVariant,
                                  ),
                            ),
                          ],
                          const SizedBox(height: 5),
                          Text(
                            'Up to ${item.maximumQuantity}',
                            style: Theme.of(context)
                                .textTheme
                                .labelSmall
                                ?.copyWith(
                                  color: PittColors.gold,
                                  fontWeight: FontWeight.w700,
                                ),
                          ),
                        ],
                      ),
                    ),
                    _QuantityButton(
                      key: Key('decrease-${item.id}'),
                      icon: Icons.remove,
                      onPressed: (_quantities[item.id] ?? 0) > 0
                          ? () => _change(item, -1)
                          : null,
                    ),
                    SizedBox(
                      width: 34,
                      child: Text(
                        '${_quantities[item.id]}',
                        textAlign: TextAlign.center,
                        style: Theme.of(context).textTheme.titleLarge,
                      ),
                    ),
                    _QuantityButton(
                      key: Key('increase-${item.id}'),
                      icon: Icons.add,
                      emphasized: true,
                      onPressed:
                          (_quantities[item.id] ?? 0) < item.maximumQuantity
                              ? () => _change(item, 1)
                              : null,
                    ),
                  ],
                ),
              ),
            ),
          ),
        const SizedBox(height: 2),
        Text('Note (optional)', style: Theme.of(context).textTheme.titleSmall),
        const SizedBox(height: 8),
        TextField(
          controller: _notesController,
          maxLength: 500,
          maxLines: 3,
          inputFormatters: [
            FilteringTextInputFormatter.deny(
              RegExp(r'[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F-\u009F]'),
            ),
          ],
          decoration: const InputDecoration(
            hintText: 'Add a note for your RA…',
          ),
        ),
        const SizedBox(height: 12),
        FilledButton.icon(
          onPressed: widget.isSubmitting || !hasSelection ? null : _submit,
          icon: widget.isSubmitting
              ? const SizedBox.square(
                  dimension: 18,
                  child: CircularProgressIndicator(strokeWidth: 2))
              : const Icon(Icons.send_outlined),
          label: const Text('Submit request'),
        ),
      ],
    );
  }
}

class VacuumRequestPanel extends StatefulWidget {
  const VacuumRequestPanel({super.key});

  @override
  State<VacuumRequestPanel> createState() => _VacuumRequestPanelState();
}

class _VacuumRequestPanelState extends State<VacuumRequestPanel> {
  String _duration = '1 hour';
  TimeOfDay? _pickupTime;

  @override
  Widget build(BuildContext context) {
    return ListView(
      padding: const EdgeInsets.all(16),
      children: [
        Center(
          child: Column(
            children: [
              Container(
                width: 108,
                height: 108,
                decoration: BoxDecoration(
                  color: PittColors.paleGold,
                  borderRadius: BorderRadius.circular(32),
                ),
                child: const Icon(
                  Icons.cleaning_services_outlined,
                  size: 54,
                  color: PittColors.deepNavy,
                ),
              ),
              const SizedBox(height: 18),
              Text('Borrow a vacuum',
                  style: Theme.of(context).textTheme.headlineSmall),
              const SizedBox(height: 6),
              Text(
                'Reserve shared equipment from your residence hall staff.',
                textAlign: TextAlign.center,
                style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                      color: Theme.of(context).colorScheme.onSurfaceVariant,
                    ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 20),
        const PittInfoBanner(
          icon: Icons.schedule_outlined,
          title: 'Vacuum checkout',
          body: 'Choose a pickup time and expected borrowing window.',
        ),
        const SizedBox(height: 20),
        Text('Preferred pickup',
            style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 8),
        OutlinedButton.icon(
          onPressed: () async {
            final value = await showTimePicker(
                context: context, initialTime: TimeOfDay.now());
            if (value != null) setState(() => _pickupTime = value);
          },
          icon: const Icon(Icons.calendar_today_outlined),
          label: Text(_pickupTime?.format(context) ?? 'Choose a pickup time'),
        ),
        const SizedBox(height: 18),
        Text('Expected duration',
            style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 8),
        SegmentedButton<String>(
          segments: const [
            ButtonSegment(value: '1 hour', label: Text('1 hour')),
            ButtonSegment(value: '2 hours', label: Text('2 hours')),
            ButtonSegment(value: 'Same day', label: Text('Same day')),
          ],
          selected: {_duration},
          onSelectionChanged: (value) =>
              setState(() => _duration = value.first),
        ),
        const SizedBox(height: 18),
        Text('Note (optional)', style: Theme.of(context).textTheme.titleSmall),
        const SizedBox(height: 8),
        const TextField(
          maxLines: 3,
          decoration: InputDecoration(
            hintText: 'Add a note for your RA…',
          ),
        ),
        const SizedBox(height: 20),
        FilledButton.icon(
          onPressed: () => ScaffoldMessenger.of(context).showSnackBar(
            const SnackBar(
                content: Text('Vacuum availability requests are coming next.')),
          ),
          icon: const Icon(Icons.event_available),
          label: const Text('Check availability'),
        ),
      ],
    );
  }
}

class _QuantityButton extends StatelessWidget {
  const _QuantityButton({
    super.key,
    required this.icon,
    required this.onPressed,
    this.emphasized = false,
  });

  final IconData icon;
  final VoidCallback? onPressed;
  final bool emphasized;

  @override
  Widget build(BuildContext context) {
    final enabled = onPressed != null;
    return IconButton(
      onPressed: onPressed,
      constraints: const BoxConstraints.tightFor(width: 38, height: 38),
      padding: EdgeInsets.zero,
      style: IconButton.styleFrom(
        backgroundColor: emphasized && enabled
            ? PittColors.gold
            : Theme.of(context).colorScheme.surface,
        foregroundColor: emphasized
            ? PittColors.deepNavy
            : Theme.of(context).colorScheme.onSurface,
        disabledForegroundColor:
            Theme.of(context).colorScheme.onSurface.withValues(alpha: 0.38),
        side: emphasized
            ? BorderSide.none
            : const BorderSide(color: PittColors.border),
      ),
      icon: Icon(icon, size: 20),
    );
  }
}
