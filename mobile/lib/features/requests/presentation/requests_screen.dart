import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class RequestsScreen extends ConsumerWidget {
  const RequestsScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(authControllerProvider).currentUser;
    final role = user?.role ?? 'Unknown';

    final sections = switch (role) {
      'Student' => const [
          'Create supply request',
          'Active requests',
          'Request history',
          'Personal tasks',
        ],
      'RA' => const [
          'Incoming requests',
          'Assigned tasks',
          'Completed requests',
        ],
      'RD' => const [
          'Hall-wide request overview',
          'Task status dashboard',
        ],
      'HousingAdmin' => const [
          'Administrative request oversight',
        ],
      _ => const ['No request actions available'],
    };

    return Scaffold(
      appBar: AppBar(title: const Text('Requests')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Text('Signed in as ${user?.displayName ?? 'Unknown'} ($role)'),
          const SizedBox(height: 16),
          ...sections.map(
            (item) => Card(
              child: ListTile(
                leading: const Icon(Icons.construction),
                title: Text(item),
                subtitle: const Text('Placeholder — API integration coming next milestone'),
              ),
            ),
          ),
        ],
      ),
    );
  }
}
