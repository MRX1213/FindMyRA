import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/features/admin/data/admin_user_models.dart';
import 'package:findmyra_mobile/features/admin/data/admin_user_repository.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

final adminUserRepositoryProvider = Provider<AdminUserRepository>((ref) {
  return AdminUserRepository(
    config: ref.watch(appConfigProvider),
    authRepository: ref.watch(authRepositoryProvider),
  );
});

final adminUsersProvider = FutureProvider.autoDispose
    .family<AdminUserPage, AdminUserQuery>((ref, query) {
  return ref
      .watch(adminUserRepositoryProvider)
      .fetchUsers(search: query.search, page: query.page);
});
