import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class DevLoginScreen extends ConsumerWidget {
  const DevLoginScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final authState = ref.watch(authControllerProvider);
    final devUsers = ref.watch(devUsersProvider);

    return Scaffold(
      body: SafeArea(
        top: false,
        child: Column(
          children: [
            const PittHeroHeader(
              eyebrow: 'Pitt Residence Life',
              title: 'Welcome to FindMyRA',
              subtitle:
                  'Housing support, requests, and community—all in one place.',
            ),
            Expanded(
              child: devUsers.when(
                loading: () => const Center(child: CircularProgressIndicator()),
                error: (_, __) => _LoginLoadError(
                  onRetry: () => ref.invalidate(devUsersProvider),
                ),
                data: (users) => ListView.separated(
                  padding: const EdgeInsets.fromLTRB(16, 20, 16, 32),
                  itemCount: users.length + 2,
                  separatorBuilder: (_, __) => const SizedBox(height: 12),
                  itemBuilder: (context, index) {
                    if (index == 0) {
                      return const PittInfoBanner(
                        icon: Icons.science_outlined,
                        title: 'Demonstration access',
                        body:
                            'Choose a seeded role below. University SSO will replace this screen in production.',
                        gold: true,
                      );
                    }
                    if (index == 1) {
                      return const Padding(
                        padding: EdgeInsets.only(top: 8, bottom: 2),
                        child: PittSectionHeader(
                          title: 'Choose your demo role',
                          subtitle:
                              'Preview the experience for each housing role.',
                        ),
                      );
                    }
                    final user = users[index - 2];
                    return _DevAccountCard(
                      displayName: user.displayName,
                      role: user.role,
                      email: user.email,
                      isLoading: authState.isLoading,
                      onTap: authState.isLoading
                          ? null
                          : () => ref
                              .read(authControllerProvider.notifier)
                              .loginWithDevUser(user.id),
                    );
                  },
                ),
              ),
            ),
            if (authState.errorMessage != null)
              Container(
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
          ],
        ),
      ),
    );
  }
}

class _DevAccountCard extends StatelessWidget {
  const _DevAccountCard({
    required this.displayName,
    required this.role,
    required this.email,
    required this.isLoading,
    required this.onTap,
  });

  final String displayName;
  final String role;
  final String email;
  final bool isLoading;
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
              const SizedBox(width: 12),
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

  String _roleLabel(String value) => switch (value) {
        'HousingAdmin' => 'Housing administrator',
        'RD' => 'Resident director',
        'RA' => 'Resident assistant',
        _ => value,
      };
}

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
