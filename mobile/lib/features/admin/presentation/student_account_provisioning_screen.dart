import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/features/admin/data/student_account_models.dart';
import 'package:findmyra_mobile/features/admin/data/student_account_providers.dart';
import 'package:findmyra_mobile/features/admin/data/student_account_repository.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

class StudentAccountProvisioningScreen extends ConsumerStatefulWidget {
  const StudentAccountProvisioningScreen({super.key});

  @override
  ConsumerState<StudentAccountProvisioningScreen> createState() =>
      _StudentAccountProvisioningScreenState();
}

class _StudentAccountProvisioningScreenState
    extends ConsumerState<StudentAccountProvisioningScreen> {
  final _formKey = GlobalKey<FormState>();
  final _nameController = TextEditingController();
  final _emailController = TextEditingController();
  StudentPlacementOption? _selectedPlacement;
  bool _isSubmitting = false;

  @override
  void dispose() {
    _nameController.dispose();
    _emailController.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate() || _selectedPlacement == null) {
      return;
    }
    setState(() => _isSubmitting = true);
    try {
      final account =
          await ref.read(studentAccountRepositoryProvider).provision(
                displayName: _nameController.text,
                email: _emailController.text,
                sectionId: _selectedPlacement!.sectionId,
              );
      if (!mounted) return;
      await showDialog<void>(
        context: context,
        builder: (context) => AlertDialog(
          title: const Text('Student account created'),
          content: Text(
            '${account.displayName} can sign in with University SSO using ${account.email}.\n\n'
            'Placement: ${account.residenceHallName}, ${account.sectionName}.',
          ),
          actions: [
            FilledButton(
              onPressed: () => Navigator.of(context).pop(),
              child: const Text('Done'),
            ),
          ],
        ),
      );
      if (mounted) Navigator.of(context).pop();
    } catch (error) {
      if (!mounted) return;
      final message = error is StudentAccountProvisioningException
          ? error.message
          : 'Could not create the student account. Please try again.';
      ScaffoldMessenger.of(context)
          .showSnackBar(SnackBar(content: Text(message)));
    } finally {
      if (mounted) setState(() => _isSubmitting = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final placements = ref.watch(studentPlacementOptionsProvider);
    return Scaffold(
      appBar: AppBar(title: const Text('Create student account')),
      body: placements.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (_, __) => Center(
          child: FilledButton.icon(
            onPressed: () => ref.invalidate(studentPlacementOptionsProvider),
            icon: const Icon(Icons.refresh),
            label: const Text('Reload placements'),
          ),
        ),
        data: (options) => Form(
          key: _formKey,
          child: ListView(
            padding: const EdgeInsets.fromLTRB(16, 18, 16, 32),
            children: [
              const PittInfoBanner(
                icon: Icons.admin_panel_settings_outlined,
                title: 'Pre-generate a student account',
                body:
                    'Use the student’s legal name, university email, and active housing placement. The student will use University SSO instead of a local password.',
                gold: true,
              ),
              const SizedBox(height: 22),
              Text('Student identity',
                  style: Theme.of(context).textTheme.titleLarge),
              const SizedBox(height: 12),
              TextFormField(
                controller: _nameController,
                textCapitalization: TextCapitalization.words,
                decoration: const InputDecoration(
                  labelText: 'Legal name',
                  hintText: 'First and last name',
                ),
                validator: (value) => value == null || value.trim().length < 2
                    ? 'Enter the student’s legal name.'
                    : null,
              ),
              const SizedBox(height: 12),
              TextFormField(
                controller: _emailController,
                keyboardType: TextInputType.emailAddress,
                decoration: const InputDecoration(
                  labelText: 'University email',
                  hintText: 'student@university.edu',
                ),
                validator: (value) => value == null || !value.contains('@')
                    ? 'Enter a valid university email.'
                    : null,
              ),
              const SizedBox(height: 24),
              Text('Housing placement',
                  style: Theme.of(context).textTheme.titleLarge),
              const SizedBox(height: 12),
              DropdownButtonFormField<StudentPlacementOption>(
                initialValue: _selectedPlacement,
                isExpanded: true,
                decoration:
                    const InputDecoration(labelText: 'Hall and section'),
                items: options
                    .map((option) => DropdownMenuItem(
                          value: option,
                          child: Text(option.label,
                              overflow: TextOverflow.ellipsis),
                        ))
                    .toList(),
                onChanged: _isSubmitting
                    ? null
                    : (value) => setState(() => _selectedPlacement = value),
                validator: (value) =>
                    value == null ? 'Choose a placement.' : null,
              ),
              const SizedBox(height: 28),
              FilledButton.icon(
                onPressed: _isSubmitting ? null : _submit,
                icon: _isSubmitting
                    ? const SizedBox.square(
                        dimension: 18,
                        child: CircularProgressIndicator(strokeWidth: 2),
                      )
                    : const Icon(Icons.person_add_alt_1),
                label: Text(_isSubmitting
                    ? 'Creating account…'
                    : 'Create student account'),
              ),
              const SizedBox(height: 12),
              Text(
                'No password is created or displayed. University SSO will establish the student’s login identity.',
                textAlign: TextAlign.center,
                style: Theme.of(context).textTheme.bodySmall?.copyWith(
                      color: PittColors.navy,
                    ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
