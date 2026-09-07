import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/features/requests/data/task_models.dart';
import 'package:findmyra_mobile/features/requests/data/task_repository.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

final taskRepositoryProvider = Provider<TaskRepository>((ref) {
  return TaskRepository(
    config: ref.watch(appConfigProvider),
    authRepository: ref.watch(authRepositoryProvider),
  );
});

final assignedTasksProvider = FutureProvider.autoDispose<List<RdTaskSummary>>(
  (ref) => ref.watch(taskRepositoryProvider).fetchAssignedTasks(),
);
