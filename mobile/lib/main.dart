import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:findmyra_mobile/core/push/push_providers.dart';
import 'package:findmyra_mobile/core/realtime/chat_realtime_providers.dart';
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

class _FindMyRaAppState extends ConsumerState<FindMyRaApp>
    with WidgetsBindingObserver {
  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    realtimeSessionTeardown =
        () => ref.read(chatRealtimeProvider).disconnect();
    Future.microtask(() async {
      if (!mounted) return;
      await ref
          .read(pushMessagingServiceProvider)
          .start(requestPermission: false);
    });
    Future.microtask(
        () => ref.read(authControllerProvider.notifier).bootstrap());
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed &&
        ref.read(authControllerProvider).isAuthenticated) {
      Future.microtask(() async {
        if (mounted) {
          await ref.read(pushMessagingServiceProvider).onAuthenticated();
        }
      });
    }
  }

  @override
  void dispose() {
    realtimeSessionTeardown = null;
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    ref.listen(authControllerProvider, (previous, next) {
      if (next.isAuthenticated &&
          (previous?.isAuthenticated != true ||
              previous?.currentUser?.id != next.currentUser?.id)) {
        Future.microtask(() async {
          if (mounted) {
            await ref.read(pushMessagingServiceProvider).onAuthenticated();
          }
        });
      }
    });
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
