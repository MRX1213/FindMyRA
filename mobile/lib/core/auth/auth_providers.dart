import 'package:findmyra_mobile/core/auth/auth_repository.dart';
import 'package:findmyra_mobile/core/config/app_config.dart';
import 'package:findmyra_mobile/core/push/push_providers.dart';
import 'package:findmyra_mobile/core/theme/app_theme_mode.dart';
import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:findmyra_mobile/shared/models/housing_catalog_models.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

final appConfigProvider =
    Provider<AppConfig>((ref) => AppConfig.fromEnvironment());

/// Optional realtime teardown registered by app bootstrap (avoids import cycles).
Future<void> Function()? realtimeSessionTeardown;

final authRepositoryProvider = Provider<AuthRepository>((ref) {
  return AuthRepository(
      config: ref.watch(appConfigProvider),
      beforeSessionChange: () async {
        await ref.read(pushMessagingServiceProvider).onLogoutOrAccountSwitch();
        await realtimeSessionTeardown?.call();
      });
});

class AuthState {
  const AuthState({
    this.isLoading = false,
    this.isAuthenticated = false,
    this.currentUser,
    this.errorMessage,
  });

  final bool isLoading;
  final bool isAuthenticated;
  final CurrentUser? currentUser;
  final String? errorMessage;

  AuthState copyWith({
    bool? isLoading,
    bool? isAuthenticated,
    CurrentUser? currentUser,
    String? errorMessage,
    bool clearError = false,
  }) {
    return AuthState(
      isLoading: isLoading ?? this.isLoading,
      isAuthenticated: isAuthenticated ?? this.isAuthenticated,
      currentUser: currentUser ?? this.currentUser,
      errorMessage: clearError ? null : errorMessage ?? this.errorMessage,
    );
  }
}

class AuthController extends StateNotifier<AuthState> {
  AuthController(this._repository) : super(const AuthState());

  final AuthRepository _repository;

  Future<void> bootstrap() async {
    state = state.copyWith(isLoading: true, clearError: true);
    try {
      final token = await _repository.readAccessToken();
      if (token == null) {
        state = state.copyWith(isLoading: false, isAuthenticated: false);
        return;
      }

      final user = await _repository.fetchCurrentUser();
      state = state.copyWith(
        isLoading: false,
        isAuthenticated: true,
        currentUser: user,
      );
    } catch (_) {
      await _repository.logout();
      state = state.copyWith(isLoading: false, isAuthenticated: false);
    }
  }

  Future<void> loginWithDevUser(String userId) async {
    state = state.copyWith(isLoading: true, clearError: true);
    try {
      await _repository.loginWithDevUser(userId);
      final user = await _repository.fetchCurrentUser();
      state = state.copyWith(
        isLoading: false,
        isAuthenticated: true,
        currentUser: user,
      );
    } catch (error) {
      state = state.copyWith(
        isLoading: false,
        isAuthenticated: false,
        errorMessage:
            'Development login failed. Check that the API is running.',
      );
    }
  }

  Future<EmailCodeChallenge> requestEmailCode(String email) =>
      _repository.requestEmailCode(email);

  Future<void> loginWithEmailCode(
      String challengeId, String email, String code) async {
    state = state.copyWith(isLoading: true, clearError: true);
    try {
      await _repository.verifyEmailCode(challengeId, email, code);
      final user = await _repository.fetchCurrentUser();
      state = state.copyWith(
        isLoading: false,
        isAuthenticated: true,
        currentUser: user,
      );
    } catch (_) {
      state = state.copyWith(
        isLoading: false,
        isAuthenticated: false,
        errorMessage: 'That code is invalid or expired. Request a new code.',
      );
      rethrow;
    }
  }

  Future<void> saveOnboarding(Map<String, dynamic> payload) async {
    state = state.copyWith(isLoading: true, clearError: true);
    try {
      final user = await _repository.updateOnboarding(payload);
      state = state.copyWith(
        isLoading: false,
        isAuthenticated: true,
        currentUser: user,
      );
    } catch (_) {
      state = state.copyWith(
        isLoading: false,
        errorMessage: 'Could not save your profile. Try again.',
      );
      rethrow;
    }
  }

  Future<void> logout() async {
    await _repository.logout();
    state = const AuthState();
  }
}

final authControllerProvider =
    StateNotifierProvider<AuthController, AuthState>((ref) {
  return AuthController(ref.watch(authRepositoryProvider));
});

final devUsersProvider = FutureProvider<List<DevUser>>((ref) async {
  final config = ref.watch(appConfigProvider);
  if (!config.enableDevLogin) {
    return const <DevUser>[];
  }
  return ref.watch(authRepositoryProvider).fetchDevUsers();
});

final housingCatalogProvider = FutureProvider<HousingCatalog>((ref) async {
  return ref.watch(authRepositoryProvider).fetchHousingCatalog();
});

class ThemeModeController extends StateNotifier<AppThemeMode> {
  ThemeModeController() : super(AppThemeMode.light);

  void setMode(AppThemeMode mode) => state = mode;
}

final themeModeProvider =
    StateNotifierProvider<ThemeModeController, AppThemeMode>((ref) {
  return ThemeModeController();
});
