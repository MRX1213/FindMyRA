import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/features/admin/data/student_account_models.dart';
import 'package:findmyra_mobile/features/admin/data/student_account_repository.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

final studentAccountRepositoryProvider =
    Provider<StudentAccountRepository>((ref) {
  return StudentAccountRepository(
    config: ref.watch(appConfigProvider),
    authRepository: ref.watch(authRepositoryProvider),
  );
});

final studentPlacementOptionsProvider =
    FutureProvider<List<StudentPlacementOption>>((ref) async {
  return ref.watch(studentAccountRepositoryProvider).fetchPlacementOptions();
});
