import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/features/housing_confirmation/data/housing_confirmation_models.dart';
import 'package:findmyra_mobile/features/housing_confirmation/data/housing_confirmation_repository.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

final housingConfirmationRepositoryProvider =
    Provider<HousingConfirmationRepository>((ref) {
  return HousingConfirmationRepository(
    config: ref.watch(appConfigProvider),
    authRepository: ref.watch(authRepositoryProvider),
  );
});

final pendingHousingConfirmationsProvider =
    FutureProvider.autoDispose<List<PendingHousingConfirmation>>((ref) {
  return ref.watch(housingConfirmationRepositoryProvider).fetchPending();
});
