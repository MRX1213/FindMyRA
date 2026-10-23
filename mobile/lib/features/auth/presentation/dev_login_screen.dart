import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/features/auth/presentation/email_login_card.dart';
import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:findmyra_mobile/shared/widgets/alpha_notice.dart';
import 'package:findmyra_mobile/shared/widgets/auth_shell.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class DevLoginScreen extends ConsumerWidget {
  const DevLoginScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final authState = ref.watch(authControllerProvider);
    final config = ref.watch(appConfigProvider);
    final showDevLogin = config.enableDevLogin;
    final devUsers = showDevLogin ? ref.watch(devUsersProvider) : null;

    return AuthShell(
      footer: authState.errorMessage == null
          ? null
          : Container(
              width: double.infinity,
              color: const Color(0xFFFDE7E5),
              padding:
                  const EdgeInsets.symmetric(horizontal: 18, vertical: 12),
              child: Text(
                authState.errorMessage!,
                textAlign: TextAlign.center,
                style: const TextStyle(
                  color: PittColors.danger,
                  fontWeight: FontWeight.w700,
                ),
              ),
            ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          SchoolEmailLoginCard(
            embedInShell: false,
            isLoading: authState.isLoading,
            onRequestCode: (email) => ref
                .read(authControllerProvider.notifier)
                .requestEmailCode(email),
            onVerifyCode: (challengeId, email, code) => ref
                .read(authControllerProvider.notifier)
                .loginWithEmailCode(challengeId, email, code),
          ),
          const SizedBox(height: 24),
          const AlphaTestingNotice(),
          if (showDevLogin) ...[
            const SizedBox(height: 28),
            ..._buildDevSection(
              context,
              ref,
              authState.isLoading,
              devUsers!,
            ),
          ],
        ],
      ),
    );
  }

  List<Widget> _buildDevSection(
    BuildContext context,
    WidgetRef ref,
    bool isLoading,
    AsyncValue<List<DevUser>> devUsers,
  ) {
    return [
      const PittInfoBanner(
        icon: Icons.science_outlined,
        title: 'Demonstration access',
        body:
            'Choose a seeded role below. This shortcut is available only when ENABLE_DEV_LOGIN is on.',
        gold: true,
      ),
      const SizedBox(height: 16),
      const PittSectionHeader(
        title: 'Choose your demo role',
        subtitle: 'Preview the experience for each housing role.',
      ),
      const SizedBox(height: 12),
      devUsers.when(
        loading: () => const Padding(
          padding: EdgeInsets.all(24),
          child: Center(child: CircularProgressIndicator()),
        ),
        error: (_, __) => _LoginLoadError(
          onRetry: () => ref.invalidate(devUsersProvider),
        ),
        data: (users) => Column(
          children: [
            for (var index = 0; index < users.length; index++) ...[
              if (index > 0) const SizedBox(height: 12),
              _DevAccountCard(
                displayName: users[index].displayName,
                role: users[index].role,
                email: users[index].email,
                isLoading: isLoading,
                onEdit: isLoading
                    ? null
                    : () => _editDevUser(context, ref, users[index]),
                onTap: isLoading
                    ? null
                    : () => ref
                        .read(authControllerProvider.notifier)
                        .loginWithDevUser(users[index].id),
              ),
            ],
          ],
        ),
      ),
    ];
  }

  Future<void> _editDevUser(
      BuildContext context, WidgetRef ref, DevUser user) async {
    final role = await showDialog<String>(
      context: context,
      builder: (dialogContext) {
        var selectedRole = user.role;
        return StatefulBuilder(
          builder: (context, setState) => AlertDialog(
            title: Text('Edit ${user.displayName}'),
            content: DropdownButtonFormField<String>(
              initialValue: selectedRole,
              decoration: const InputDecoration(labelText: 'Demo role'),
              items: const [
                DropdownMenuItem(value: 'Student', child: Text('Student')),
                DropdownMenuItem(
                    value: 'RA', child: Text('Resident assistant')),
                DropdownMenuItem(value: 'RD', child: Text('Resident director')),
                DropdownMenuItem(
                  value: 'HousingAdmin',
                  child: Text('Housing administrator'),
                ),
              ],
              onChanged: (value) {
                if (value != null) setState(() => selectedRole = value);
              },
            ),
            actions: [
              TextButton(
                onPressed: () => Navigator.of(dialogContext).pop(),
                child: const Text('Cancel'),
              ),
              FilledButton(
                onPressed: () => Navigator.of(dialogContext).pop(selectedRole),
                child: const Text('Save role'),
              ),
            ],
          ),
        );
      },
    );
    if (role == null || role == user.role) return;

    try {
      await ref.read(authRepositoryProvider).updateDevUserRole(user.id, role);
      ref.invalidate(devUsersProvider);
      if (context.mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          SnackBar(
            content: Text('${user.displayName} is now ${_roleLabel(role)}.'),
          ),
        );
      }
    } catch (_) {
      if (context.mounted) {
        ScaffoldMessenger.of(context).showSnackBar(
          const SnackBar(content: Text('Could not update the demo role.')),
        );
      }
    }
  }
}

class _DevAccountCard extends StatelessWidget {
  const _DevAccountCard({
    required this.displayName,
    required this.role,
    required this.email,
    required this.isLoading,
    required this.onEdit,
    required this.onTap,
  });

  final String displayName;
  final String role;
  final String email;
  final bool isLoading;
  final VoidCallback? onEdit;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    return Card(
      child: InkWell(
        onTap: onTap,
        borderRadius: BorderRadius.circular(20),
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Row(
            children: [
              PittInitialsAvatar(
                  label: displayName, inverted: role == 'Student'),
              const SizedBox(width: 14),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(displayName,
                        style: Theme.of(context).textTheme.titleMedium),
                    const SizedBox(height: 4),
                    Text(
                      email,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: Theme.of(context).textTheme.bodySmall?.copyWith(
                            color:
                                Theme.of(context).colorScheme.onSurfaceVariant,
                          ),
                    ),
                    const SizedBox(height: 9),
                    Container(
                      padding: const EdgeInsets.symmetric(
                          horizontal: 9, vertical: 5),
                      decoration: BoxDecoration(
                        color: PittColors.paleBlue,
                        borderRadius: BorderRadius.circular(999),
                      ),
                      child: Text(
                        _roleLabel(role),
                        style: Theme.of(context).textTheme.labelSmall?.copyWith(
                              color: PittColors.navy,
                              fontWeight: FontWeight.w800,
                            ),
                      ),
                    ),
                  ],
                ),
              ),
              const SizedBox(width: 4),
              IconButton(
                onPressed: onEdit,
                tooltip: 'Edit demo role',
                icon: const Icon(Icons.edit_outlined),
              ),
              if (isLoading)
                const SizedBox.square(
                  dimension: 22,
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              else
                Container(
                  width: 42,
                  height: 42,
                  decoration: BoxDecoration(
                    color: PittColors.gold,
                    borderRadius: BorderRadius.circular(13),
                  ),
                  child: const Icon(Icons.arrow_forward_rounded,
                      color: PittColors.deepNavy),
                ),
            ],
          ),
        ),
      ),
    );
  }
}

String _roleLabel(String value) => switch (value) {
      'HousingAdmin' => 'Housing administrator',
      'RD' => 'Resident director',
      'RA' => 'Resident assistant',
      _ => 'Student',
    };

class _LoginLoadError extends StatelessWidget {
  const _LoginLoadError({required this.onRetry});

  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(28),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            const Icon(Icons.cloud_off_outlined,
                size: 48, color: PittColors.navy),
            const SizedBox(height: 14),
            Text('Demo accounts are unavailable',
                style: Theme.of(context).textTheme.titleLarge),
            const SizedBox(height: 6),
            const Text(
              'Start the local API, then try loading the seeded roles again.',
              textAlign: TextAlign.center,
            ),
            const SizedBox(height: 18),
            FilledButton.icon(
              onPressed: onRetry,
              icon: const Icon(Icons.refresh),
              label: const Text('Try again'),
            ),
          ],
        ),
      ),
    );
  }
}
