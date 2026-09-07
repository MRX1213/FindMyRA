import 'package:flutter/material.dart';

class HousingAdminAccountAction extends StatelessWidget {
  const HousingAdminAccountAction({super.key, required this.onPressed});

  final VoidCallback onPressed;

  @override
  Widget build(BuildContext context) {
    return OutlinedButton.icon(
      onPressed: onPressed,
      icon: const Icon(Icons.person_add_alt_1),
      label: const Text('Create student account'),
    );
  }
}
