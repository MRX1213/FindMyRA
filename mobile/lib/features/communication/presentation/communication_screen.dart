import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class CommunicationScreen extends ConsumerWidget {
  const CommunicationScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(authControllerProvider).currentUser;
    final role = user?.role ?? 'Unknown';

    final sections = switch (role) {
      'Student' => const [
          'Announcements for your section',
          'Direct chat with assigned RA',
          'Section group chat',
        ],
      'RA' => const [
          'Section announcements',
          'Message assigned students',
          'Section group chat',
        ],
      'RD' => const [
          'Residence hall announcements',
          'Cross-section operational updates',
        ],
      'HousingAdmin' => const [
          'System-wide communication oversight',
        ],
      _ => const ['No communication actions available'],
    };

    return Scaffold(
      appBar: AppBar(title: const Text('Communication')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Text('Role-aware communication area for $role'),
          const SizedBox(height: 16),
          ...sections.map(
            (item) => Card(
              child: ListTile(
                leading: const Icon(Icons.chat_bubble_outline),
                title: Text(item),
                subtitle: const Text('Messaging and SignalR arrive after core authorization tests'),
              ),
            ),
          ),
        ],
      ),
    );
  }
}
