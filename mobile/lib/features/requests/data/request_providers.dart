import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/features/requests/data/request_models.dart';
import 'package:findmyra_mobile/features/requests/data/request_repository.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

final requestRepositoryProvider = Provider<RequestRepository>((ref) {
  return RequestRepository(
    config: ref.watch(appConfigProvider),
    authRepository: ref.watch(authRepositoryProvider),
  );
});

final supplyCatalogProvider =
    FutureProvider.autoDispose<List<SupplyItem>>((ref) {
  return ref.watch(requestRepositoryProvider).fetchCatalog();
});

final supplyRequestsProvider =
    FutureProvider.autoDispose<List<SupplyRequestSummary>>((ref) {
  return ref.watch(requestRepositoryProvider).fetchRequests();
});
