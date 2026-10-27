import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/auth/staff_access.dart';
import 'package:findmyra_mobile/core/push/push_providers.dart';
import 'package:findmyra_mobile/core/theme/app_theme.dart';
import 'package:findmyra_mobile/core/theme/app_theme_mode.dart';
import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/features/admin/presentation/owner_users_screen.dart';
import 'package:findmyra_mobile/features/housing_confirmation/presentation/housing_confirmation_screen.dart';
import 'package:findmyra_mobile/shared/widgets/alpha_notice.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class ProfileScreen extends ConsumerWidget {
  const ProfileScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final authState = ref.watch(authControllerProvider);
    final user = authState.currentUser;
    final themeMode = ref.watch(themeModeProvider);

    final displayName = user?.displayName ?? 'Unknown user';
    final role = user?.role ?? 'Pitt resident';

    return Scaffold(
      body: SafeArea(
        top: false,
        child: Column(
          children: [
            PittHeroHeader(
              eyebrow: 'FindMyRA account',
              title: displayName,
              subtitle: '$role • ${user?.email ?? ''}',
              trailing: PittInitialsAvatar(
                label: displayName,
                size: 58,
                inverted: true,
              ),
              padding: const EdgeInsets.fromLTRB(20, 18, 20, 20),
            ),
            Expanded(
              child: ListView(
                padding: const EdgeInsets.fromLTRB(16, 18, 16, 32),
                children: [
                  const PittSectionHeader(
                    title: 'Housing profile',
                    subtitle: 'Your active university housing relationship.',
                  ),
                  const SizedBox(height: 12),
                  Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        children: [
                          _ProfileDetail(
                            icon: Icons.badge_outlined,
                            label: 'Role',
                            value: _roleLabel(role),
                          ),
                          if (user?.currentHousingAssignment != null) ...[
                            const Divider(height: 25),
                            _ProfileDetail(
                              icon: Icons.meeting_room_outlined,
                              label: 'Section',
                              value:
                                  user!.currentHousingAssignment!.sectionName,
                            ),
                            const Divider(height: 25),
                            _ProfileDetail(
                              icon: Icons.apartment_outlined,
                              label: 'Residence hall',
                              value: user
                                  .currentHousingAssignment!.residenceHallName,
                            ),
                          ],
                          if (user?.currentStaffAssignment != null) ...[
                            const Divider(height: 25),
                            _ProfileDetail(
                              icon: Icons.apartment_outlined,
                              label: 'Residence hall',
                              value: user!
                                  .currentStaffAssignment!.residenceHallName,
                            ),
                            if (user.currentStaffAssignment!.sectionName !=
                                null) ...[
                              const Divider(height: 25),
                              _ProfileDetail(
                                icon: Icons.meeting_room_outlined,
                                label: 'Section',
                                value:
                                    user.currentStaffAssignment!.sectionName!,
                              ),
                            ],
                          ],
                        ],
                      ),
                    ),
                  ),
                  if (canConfirmHousing(user) || canManageUsers(user)) ...[
                    const SizedBox(height: 22),
                    const PittSectionHeader(title: 'Staff tools'),
                    const SizedBox(height: 12),
                    Card(
                      child: Column(
                        children: [
                          if (canConfirmHousing(user))
                            ListTile(
                              leading: const Icon(Icons.fact_check_outlined),
                              title: const Text('Housing confirmations'),
                              subtitle: const Text(
                                  'Review self-reported resident housing.'),
                              trailing: const Icon(Icons.chevron_right_rounded),
                              onTap: () => Navigator.of(context).push(
                                MaterialPageRoute(
                                  builder: (_) =>
                                      const HousingConfirmationScreen(),
                                ),
                              ),
                            ),
                          if (canManageUsers(user))
                            ListTile(
                              leading:
                                  const Icon(Icons.manage_accounts_outlined),
                              title: const Text('User administration'),
                              subtitle: const Text(
                                  'Search, create, and edit accounts.'),
                              trailing: const Icon(Icons.chevron_right_rounded),
                              onTap: () => Navigator.of(context).push(
                                MaterialPageRoute(
                                  builder: (_) => const OwnerUsersScreen(),
                                ),
                              ),
                            ),
                        ],
                      ),
                    ),
                  ],
                  const SizedBox(height: 22),
                  const PittSectionHeader(title: 'App preferences'),
                  const SizedBox(height: 12),
                  Card(
                    child: Padding(
                      padding: const EdgeInsets.all(16),
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Row(
                            children: [
                              const _PreferenceIcon(
                                  icon: Icons.palette_outlined),
                              const SizedBox(width: 12),
                              Expanded(
                                child: Column(
                                  crossAxisAlignment: CrossAxisAlignment.start,
                                  children: [
                                    Text('Appearance',
                                        style: Theme.of(context)
                                            .textTheme
                                            .titleMedium),
                                    Text(
                                      'Current: ${AppTheme.toFlutterThemeMode(themeMode).name}',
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
                                ),
                              ),
                            ],
                          ),
                          const SizedBox(height: 14),
                          SizedBox(
                            width: double.infinity,
                            child: SegmentedButton<AppThemeMode>(
                              segments: AppThemeMode.values
                                  .map((mode) => ButtonSegment(
                                      value: mode, label: Text(mode.label)))
                                  .toList(),
                              selected: {themeMode},
                              onSelectionChanged: (selection) => ref
                                  .read(themeModeProvider.notifier)
                                  .setMode(selection.first),
                            ),
                          ),
                          const Divider(height: 28),
                          const _NotificationOptIn(),
                        ],
                      ),
                    ),
                  ),
                  const SizedBox(height: 18),
                  const AlphaTestingNotice(),
                  const SizedBox(height: 18),
                  const PittInfoBanner(
                    icon: Icons.security_outlined,
                    title: 'Development account',
                    body:
                        'This seeded identity is for demonstration only and will be replaced by Pitt SSO.',
                    gold: true,
                  ),
                  const SizedBox(height: 18),
                  OutlinedButton.icon(
                    onPressed: authState.isLoading
                        ? null
                        : () async {
                            await ref
                                .read(authControllerProvider.notifier)
                                .logout();
                            ref.invalidate(devUsersProvider);
                          },
                    icon: const Icon(Icons.logout),
                    label: const Text('Sign out'),
                  ),
                ],
              ),
            ),
          ],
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

class _NotificationOptIn extends ConsumerStatefulWidget {
  const _NotificationOptIn();
  @override
  ConsumerState<_NotificationOptIn> createState() => _NotificationOptInState();
}

class _NotificationOptInState extends ConsumerState<_NotificationOptIn> {
  bool _busy = false;
  String? _status;

  @override
  Widget build(BuildContext context) {
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      const Text('Notifications',
          style: TextStyle(fontWeight: FontWeight.w700)),
      Text(_status ??
          'Allow private device alerts for messages and requests. '
              'You can change permission in Android settings.'),
      const SizedBox(height: 8),
      OutlinedButton.icon(
        icon: const Icon(Icons.notifications_outlined),
        label: Text(_busy ? 'Enabling…' : 'Enable notifications'),
        onPressed: _busy
            ? null
            : () async {
                setState(() => _busy = true);
                try {
                  final service = ref.read(pushMessagingServiceProvider);
                  await service.start();
                  if (mounted) {
                    setState(() => _status = service.state.statusMessage);
                  }
                } catch (_) {
                  if (mounted) {
                    setState(() =>
                        _status = 'Notifications unavailable. Try again.');
                  }
                } finally {
                  if (mounted) setState(() => _busy = false);
                }
              },
      ),
    ]);
  }
}

class _ProfileDetail extends StatelessWidget {
  const _ProfileDetail({
    required this.icon,
    required this.label,
    required this.value,
  });

  final IconData icon;
  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        _PreferenceIcon(icon: icon),
        const SizedBox(width: 12),
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(label,
                  style: Theme.of(context).textTheme.labelMedium?.copyWith(
                        color: Theme.of(context).colorScheme.onSurfaceVariant,
                      )),
              const SizedBox(height: 2),
              Text(value, style: Theme.of(context).textTheme.titleMedium),
            ],
          ),
        ),
      ],
    );
  }
}

class _PreferenceIcon extends StatelessWidget {
  const _PreferenceIcon({required this.icon});

  final IconData icon;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: 42,
      height: 42,
      decoration: BoxDecoration(
        color: PittColors.paleBlue,
        borderRadius: BorderRadius.circular(13),
      ),
      child: Icon(icon, color: PittColors.deepNavy, size: 22),
    );
  }
}
