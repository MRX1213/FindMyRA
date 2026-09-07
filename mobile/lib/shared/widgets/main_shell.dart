import 'package:findmyra_mobile/core/auth/auth_providers.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

List<String> navigationLabelsForRole(String role) => role == 'RA'
    ? const ['Tasks', 'Messages', 'Profile']
    : role == 'Student'
        ? const ['Home', 'Conversations', 'Profile']
        : const ['Home', 'Messages', 'Profile'];

class MainShell extends ConsumerWidget {
  const MainShell({super.key, required this.navigationShell});

  final StatefulNavigationShell navigationShell;

  void _onTap(int index) {
    navigationShell.goBranch(
      index,
      initialLocation: index == navigationShell.currentIndex,
    );
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final role = ref.watch(authControllerProvider).currentUser?.role ?? '';
    final labels = navigationLabelsForRole(role);
    final firstIcon =
        role == 'RA' ? Icons.task_alt_outlined : Icons.home_outlined;
    final firstSelectedIcon =
        role == 'RA' ? Icons.task_alt : Icons.home_rounded;

    return Scaffold(
      body: navigationShell,
      bottomNavigationBar: NavigationBar(
        selectedIndex: navigationShell.currentIndex,
        onDestinationSelected: _onTap,
        destinations: [
          NavigationDestination(
            icon: Icon(firstIcon),
            selectedIcon: Icon(firstSelectedIcon),
            label: labels[0],
          ),
          NavigationDestination(
            icon: const Icon(Icons.forum_outlined),
            selectedIcon: const Icon(Icons.forum),
            label: labels[1],
          ),
          NavigationDestination(
            icon: const Icon(Icons.person_outline),
            selectedIcon: const Icon(Icons.person),
            label: labels[2],
          ),
        ],
      ),
    );
  }
}
