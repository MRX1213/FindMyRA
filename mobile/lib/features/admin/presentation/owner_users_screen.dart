import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/auth/staff_access.dart';
import 'package:findmyra_mobile/core/network/api_failure.dart';
import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/features/admin/data/admin_user_models.dart';
import 'package:findmyra_mobile/features/admin/data/admin_user_providers.dart';
import 'package:findmyra_mobile/features/admin/presentation/admin_user_form_screen.dart';
import 'package:findmyra_mobile/features/admin/presentation/student_account_provisioning_screen.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

/// Owner-only user directory. Gated on `isOwner`, not the HousingAdmin role.
class OwnerUsersScreen extends ConsumerStatefulWidget {
  const OwnerUsersScreen({super.key});

  @override
  ConsumerState<OwnerUsersScreen> createState() => _OwnerUsersScreenState();
}

class _OwnerUsersScreenState extends ConsumerState<OwnerUsersScreen> {
  final _searchController = TextEditingController();
  AdminUserQuery _query = const AdminUserQuery();

  @override
  void dispose() {
    _searchController.dispose();
    super.dispose();
  }

  void _search() {
    setState(() => _query = AdminUserQuery(search: _searchController.text));
  }

  Future<void> _openForm({AdminUserSummary? user}) async {
    final changed = await Navigator.of(context).push<bool>(
      MaterialPageRoute(builder: (_) => AdminUserFormScreen(user: user)),
    );
    if (changed == true) ref.invalidate(adminUsersProvider);
  }

  @override
  Widget build(BuildContext context) {
    final currentUser = ref.watch(authControllerProvider).currentUser;
    if (!canManageUsers(currentUser)) {
      return Scaffold(
        appBar: AppBar(title: const Text('User administration')),
        body: const Center(
          child: Padding(
            padding: EdgeInsets.all(24),
            child: Text('Only the owner can manage users.'),
          ),
        ),
      );
    }

    final users = ref.watch(adminUsersProvider(_query));
    return Scaffold(
      appBar: AppBar(
        title: const Text('User administration'),
        actions: [
          IconButton(
            tooltip: 'Create student account',
            icon: const Icon(Icons.school_outlined),
            onPressed: () => Navigator.of(context).push(
              MaterialPageRoute(
                builder: (_) => const StudentAccountProvisioningScreen(),
              ),
            ),
          ),
        ],
      ),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: () => _openForm(),
        icon: const Icon(Icons.person_add_alt_1),
        label: const Text('Create user'),
      ),
      body: Column(
        children: [
          Padding(
            padding: const EdgeInsets.fromLTRB(16, 16, 16, 8),
            child: TextField(
              controller: _searchController,
              textInputAction: TextInputAction.search,
              onSubmitted: (_) => _search(),
              decoration: InputDecoration(
                labelText: 'Search users',
                hintText: 'Name or email',
                prefixIcon: const Icon(Icons.search),
                suffixIcon: IconButton(
                  tooltip: 'Search',
                  icon: const Icon(Icons.arrow_forward),
                  onPressed: _search,
                ),
              ),
            ),
          ),
          Expanded(
            child: users.when(
              loading: () => const Center(child: CircularProgressIndicator()),
              error: (error, _) => Center(
                child: Padding(
                  padding: const EdgeInsets.all(24),
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Text(error is ApiFailure
                          ? error.message
                          : 'Could not load users.'),
                      const SizedBox(height: 12),
                      FilledButton.icon(
                        onPressed: () =>
                            ref.invalidate(adminUsersProvider(_query)),
                        icon: const Icon(Icons.refresh),
                        label: const Text('Try again'),
                      ),
                    ],
                  ),
                ),
              ),
              data: (page) => _UserList(
                page: page,
                onOpen: (user) => _openForm(user: user),
                onPrevious: () => setState(() => _query = AdminUserQuery(
                    search: _query.search, page: _query.page - 1)),
                onNext: () => setState(() => _query = AdminUserQuery(
                    search: _query.search, page: _query.page + 1)),
              ),
            ),
          ),
        ],
      ),
    );
  }
}

class _UserList extends StatelessWidget {
  const _UserList({
    required this.page,
    required this.onOpen,
    required this.onPrevious,
    required this.onNext,
  });

  final AdminUserPage page;
  final ValueChanged<AdminUserSummary> onOpen;
  final VoidCallback onPrevious;
  final VoidCallback onNext;

  @override
  Widget build(BuildContext context) {
    if (page.items.isEmpty) {
      return const Center(child: Text('No users match your search.'));
    }
    return ListView(
      padding: const EdgeInsets.fromLTRB(16, 8, 16, 96),
      children: [
        for (final user in page.items)
          Card(
            child: ListTile(
              onTap: () => onOpen(user),
              leading: PittInitialsAvatar(label: user.displayName),
              title: Text(user.displayName),
              subtitle: Text([
                user.email,
                if (user.placementLabel != null) user.placementLabel!,
              ].join('\n')),
              isThreeLine: user.placementLabel != null,
              trailing: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                crossAxisAlignment: CrossAxisAlignment.end,
                children: [
                  Text(
                    user.isOwner ? 'Owner' : adminRoleLabel(user.role),
                    style: Theme.of(context).textTheme.labelSmall?.copyWith(
                          color: PittColors.navy,
                          fontWeight: FontWeight.w800,
                        ),
                  ),
                  if (!user.isActive)
                    Text(
                      'Inactive',
                      style: Theme.of(context).textTheme.labelSmall?.copyWith(
                            color: PittColors.danger,
                          ),
                    ),
                ],
              ),
            ),
          ),
        const SizedBox(height: 8),
        Row(
          mainAxisAlignment: MainAxisAlignment.spaceBetween,
          children: [
            TextButton.icon(
              onPressed: page.hasPrevious ? onPrevious : null,
              icon: const Icon(Icons.chevron_left),
              label: const Text('Previous'),
            ),
            Text('Page ${page.page} • ${page.totalCount} users'),
            TextButton.icon(
              onPressed: page.hasNext ? onNext : null,
              icon: const Icon(Icons.chevron_right),
              label: const Text('Next'),
            ),
          ],
        ),
      ],
    );
  }
}
