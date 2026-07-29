import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/routing/app_router.dart';
import 'package:findmyra_mobile/core/theme/app_theme.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  runApp(const ProviderScope(child: FindMyRaApp()));
}

class FindMyRaApp extends ConsumerStatefulWidget {
  const FindMyRaApp({super.key});

  @override
  ConsumerState<FindMyRaApp> createState() => _FindMyRaAppState();
}

class _FindMyRaAppState extends ConsumerState<FindMyRaApp> {
  @override
  void initState() {
    super.initState();
    Future.microtask(() => ref.read(authControllerProvider.notifier).bootstrap());
  }

  @override
  Widget build(BuildContext context) {
    final router = ref.watch(routerProvider);
    final themeMode = ref.watch(themeModeProvider);

    return MaterialApp.router(
      title: 'FindMyRA',
      theme: AppTheme.light(),
      darkTheme: AppTheme.dark(),
      themeMode: AppTheme.toFlutterThemeMode(themeMode),
      routerConfig: router,
    );
  }
}
