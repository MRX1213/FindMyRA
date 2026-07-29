import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/theme/app_theme.dart';
import 'package:findmyra_mobile/core/theme/app_theme_mode.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class ProfileScreen extends ConsumerWidget {
  const ProfileScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final authState = ref.watch(authControllerProvider);
    final user = authState.currentUser;
    final themeMode = ref.watch(themeModeProvider);

    return Scaffold(
      appBar: AppBar(title: const Text('Profile')),
      body: ListView(
        padding: const EdgeInsets.all(16),
        children: [
          Card(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(user?.displayName ?? 'Unknown user', style: Theme.of(context).textTheme.titleLarge),
                  const SizedBox(height: 8),
                  Text('${user?.role ?? ''} • ${user?.email ?? ''}'),
                  if (user?.currentHousingAssignment != null) ...[
                    const SizedBox(height: 12),
                    Text('Section: ${user!.currentHousingAssignment!.sectionName}'),
                    Text('Hall: ${user.currentHousingAssignment!.residenceHallName}'),
                  ],
                  if (user?.currentStaffAssignment != null) ...[
                    const SizedBox(height: 12),
                    Text('Hall: ${user!.currentStaffAssignment!.residenceHallName}'),
                    if (user.currentStaffAssignment!.sectionName != null)
                      Text('Section: ${user.currentStaffAssignment!.sectionName}'),
                  ],
                ],
              ),
            ),
          ),
          const SizedBox(height: 16),
          Text('Theme', style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 8),
          SegmentedButton<AppThemeMode>(
            segments: AppThemeMode.values
                .map((mode) => ButtonSegment(value: mode, label: Text(mode.label)))
                .toList(),
            selected: {themeMode},
            onSelectionChanged: (selection) =>
                ref.read(themeModeProvider.notifier).setMode(selection.first),
          ),
          const SizedBox(height: 8),
          Text(
            'Current Flutter theme mode: ${AppTheme.toFlutterThemeMode(themeMode).name}',
            style: Theme.of(context).textTheme.bodySmall,
          ),
          const SizedBox(height: 16),
          ListTile(
            title: const Text('Notification preferences'),
            subtitle: const Text('Placeholder — preferences API coming soon'),
            leading: const Icon(Icons.notifications_outlined),
          ),
          const SizedBox(height: 24),
          FilledButton.icon(
            onPressed: authState.isLoading
                ? null
                : () => ref.read(authControllerProvider.notifier).logout(),
            icon: const Icon(Icons.logout),
            label: const Text('Logout'),
          ),
        ],
      ),
    );
  }
}
