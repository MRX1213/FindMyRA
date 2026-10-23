import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/features/auth/presentation/dev_login_screen.dart';
import 'package:findmyra_mobile/features/communication/presentation/communication_screen.dart';
import 'package:findmyra_mobile/features/onboarding/presentation/onboarding_gate_screen.dart';
import 'package:findmyra_mobile/features/profile/presentation/profile_screen.dart';
import 'package:findmyra_mobile/features/requests/presentation/requests_screen.dart';
import 'package:findmyra_mobile/shared/widgets/main_shell.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

final routerProvider = Provider<GoRouter>((ref) {
  final authState = ref.watch(authControllerProvider);

  return GoRouter(
    initialLocation: '/login',
    refreshListenable: _RouterRefreshListenable(ref),
    redirect: (context, state) {
      final isAuthenticated = authState.isAuthenticated;
      final needsOnboarding =
          authState.currentUser?.needsOnboarding ?? false;
      final isLoggingIn = state.matchedLocation == '/login';
      final isOnboarding = state.matchedLocation == '/onboarding';

      if (!isAuthenticated && !isLoggingIn) {
        return '/login';
      }

      if (!isAuthenticated) {
        return null;
      }

      if (needsOnboarding && !isOnboarding) {
        return '/onboarding';
      }

      if (!needsOnboarding && (isLoggingIn || isOnboarding)) {
        return '/requests';
      }

      return null;
    },
    routes: [
      GoRoute(
        path: '/login',
        builder: (context, state) => const DevLoginScreen(),
      ),
      GoRoute(
        path: '/onboarding',
        builder: (context, state) => const OnboardingGateScreen(),
      ),
      StatefulShellRoute.indexedStack(
        builder: (context, state, navigationShell) =>
            MainShell(navigationShell: navigationShell),
        branches: [
          StatefulShellBranch(
            routes: [
              GoRoute(
                path: '/requests',
                builder: (context, state) => const RequestsScreen(),
              ),
            ],
          ),
          StatefulShellBranch(
            routes: [
              GoRoute(
                path: '/communication',
                builder: (context, state) => const CommunicationScreen(),
              ),
            ],
          ),
          StatefulShellBranch(
            routes: [
              GoRoute(
                path: '/profile',
                builder: (context, state) => const ProfileScreen(),
              ),
            ],
          ),
        ],
      ),
    ],
  );
});

class _RouterRefreshListenable extends ChangeNotifier {
  _RouterRefreshListenable(this._ref) {
    _ref.listen(authControllerProvider, (_, __) => notifyListeners());
  }

  final Ref _ref;
}
