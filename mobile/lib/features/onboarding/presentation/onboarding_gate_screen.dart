import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/features/onboarding/presentation/student_onboarding_screen.dart';
import 'package:findmyra_mobile/shared/models/housing_catalog_models.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class OnboardingGateScreen extends ConsumerWidget {
  const OnboardingGateScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final authState = ref.watch(authControllerProvider);
    final catalogAsync = ref.watch(housingCatalogProvider);
    final user = authState.currentUser;

    return catalogAsync.when(
      loading: () => const Scaffold(
        body: Center(child: CircularProgressIndicator()),
      ),
      error: (_, __) => Scaffold(
        body: Center(
          child: Padding(
            padding: const EdgeInsets.all(24),
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                const Text(
                  'Could not load housing catalog status.',
                  textAlign: TextAlign.center,
                ),
                const SizedBox(height: 16),
                FilledButton(
                  onPressed: () => ref.invalidate(housingCatalogProvider),
                  child: const Text('Try again'),
                ),
              ],
            ),
          ),
        ),
      ),
      data: (catalog) => StudentOnboardingScreen(
        catalog: catalog,
        initialFirstName: user?.firstName,
        initialLastName: user?.lastName,
        initialClassStanding: user?.classStanding,
        initialHousing: user?.selfReportedHousing == null
            ? null
            : HousingSelection(
                houseCode: user!.selfReportedHousing!.houseCode,
                floorCode: user.selfReportedHousing!.floorCode,
                roomCode: user.selfReportedHousing!.roomCode,
                bedLocationCode: user.selfReportedHousing!.bedLocationCode,
              ),
        isSubmitting: authState.isLoading,
        onSave: (payload) =>
            ref.read(authControllerProvider.notifier).saveOnboarding(payload),
      ),
    );
  }
}
