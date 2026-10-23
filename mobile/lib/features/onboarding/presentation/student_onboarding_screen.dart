import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/features/onboarding/presentation/housing_cascade_fields.dart';
import 'package:findmyra_mobile/shared/models/housing_catalog_models.dart';
import 'package:findmyra_mobile/shared/widgets/auth_shell.dart';
import 'package:flutter/material.dart';

class StudentOnboardingScreen extends StatefulWidget {
  const StudentOnboardingScreen({
    super.key,
    required this.catalog,
    required this.onSave,
    this.initialFirstName,
    this.initialLastName,
    this.initialClassStanding,
    this.initialHousing,
    this.isSubmitting = false,
  });

  final HousingCatalog catalog;
  final Future<void> Function(Map<String, dynamic> payload) onSave;
  final String? initialFirstName;
  final String? initialLastName;
  final String? initialClassStanding;
  final HousingSelection? initialHousing;
  final bool isSubmitting;

  @override
  State<StudentOnboardingScreen> createState() =>
      _StudentOnboardingScreenState();
}

class _StudentOnboardingScreenState extends State<StudentOnboardingScreen> {
  late final TextEditingController _firstNameController;
  late final TextEditingController _lastNameController;
  String? _classStanding;
  late HousingSelection _housing;
  String? _error;
  bool _saving = false;

  @override
  void initState() {
    super.initState();
    _firstNameController =
        TextEditingController(text: widget.initialFirstName ?? '');
    _lastNameController =
        TextEditingController(text: widget.initialLastName ?? '');
    _classStanding = widget.initialClassStanding;
    _housing = widget.initialHousing ?? const HousingSelection();
  }

  @override
  void dispose() {
    _firstNameController.dispose();
    _lastNameController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final busy = widget.isSubmitting || _saving;
    final theme = Theme.of(context);
    final isDark = theme.brightness == Brightness.dark;
    final headlineColor = isDark ? Colors.white : PittColors.deepNavy;
    final instructionColor =
        isDark ? Colors.white.withValues(alpha: 0.72) : PittColors.mutedInk;

    return AuthShell(
      child: AutofillGroup(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text(
              'Complete your profile',
              style: theme.textTheme.headlineMedium?.copyWith(
                color: headlineColor,
                fontWeight: FontWeight.w800,
                letterSpacing: -0.6,
                height: 1.15,
              ),
            ),
            const SizedBox(height: 10),
            Text(
              'Tell us your name, status, and self-reported housing so we can finish setting up your account.',
              style: theme.textTheme.bodyLarge?.copyWith(
                color: instructionColor,
                height: 1.4,
              ),
            ),
            const SizedBox(height: 28),
            TextField(
              key: const Key('onboarding-first-name'),
              controller: _firstNameController,
              enabled: !busy,
              textCapitalization: TextCapitalization.words,
              autofillHints: const [AutofillHints.givenName],
              textInputAction: TextInputAction.next,
              decoration: const InputDecoration(
                labelText: 'First name',
                prefixIcon: Icon(Icons.badge_outlined),
              ),
            ),
            const SizedBox(height: 12),
            TextField(
              key: const Key('onboarding-last-name'),
              controller: _lastNameController,
              enabled: !busy,
              textCapitalization: TextCapitalization.words,
              autofillHints: const [AutofillHints.familyName],
              textInputAction: TextInputAction.next,
              decoration: const InputDecoration(
                labelText: 'Last name',
                prefixIcon: Icon(Icons.badge_outlined),
              ),
            ),
            const SizedBox(height: 12),
            KeyedSubtree(
              key: ValueKey('class-standing-field-$_classStanding'),
              child: DropdownButtonFormField<String>(
                key: const Key('onboarding-class-standing'),
                initialValue: _classStanding,
                hint: const Text('Select status'),
                decoration: const InputDecoration(
                  labelText: 'What is your status?',
                  prefixIcon: Icon(Icons.school_outlined),
                ),
                items: const [
                  DropdownMenuItem(
                    value: 'Freshman',
                    child: Text('Freshman'),
                  ),
                  DropdownMenuItem(
                    value: 'Upperclassman',
                    child: Text('Upperclassman'),
                  ),
                ],
                onChanged: busy
                    ? null
                    : (value) => setState(() {
                          _classStanding = value;
                          _housing = _housing.copyWithClassStandingReset();
                        }),
              ),
            ),
            const SizedBox(height: 20),
            Text(
              'Housing',
              style: theme.textTheme.titleMedium?.copyWith(
                color: headlineColor,
                fontWeight: FontWeight.w700,
              ),
            ),
            const SizedBox(height: 8),
            HousingCascadeFields(
              catalog: widget.catalog,
              classStanding: _classStanding,
              selection: _housing,
              onChanged: (value) => setState(() => _housing = value),
            ),
            if (_error != null) ...[
              const SizedBox(height: 12),
              Text(
                _error!,
                style: TextStyle(
                  color: theme.colorScheme.error,
                  fontWeight: FontWeight.w600,
                ),
              ),
            ],
            const SizedBox(height: 20),
            SizedBox(
              width: double.infinity,
              height: 52,
              child: FilledButton(
                style: FilledButton.styleFrom(
                  backgroundColor: isDark ? PittColors.sky : PittColors.navy,
                  foregroundColor:
                      isDark ? PittColors.darkCanvas : Colors.white,
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(14),
                  ),
                ),
                onPressed: busy ? null : () => _submit(complete: true),
                child: busy
                    ? SizedBox.square(
                        dimension: 20,
                        child: CircularProgressIndicator(
                          strokeWidth: 2,
                          color: isDark ? PittColors.darkCanvas : Colors.white,
                        ),
                      )
                    : const Text('Finish setup'),
              ),
            ),
            TextButton(
              onPressed: busy ? null : () => _submit(complete: false),
              child: const Text('Save and finish later'),
            ),
          ],
        ),
      ),
    );
  }

  Future<void> _submit({required bool complete}) async {
    final firstName = _firstNameController.text.trim();
    final lastName = _lastNameController.text.trim();
    if (complete) {
      if (firstName.isEmpty || lastName.isEmpty) {
        setState(() => _error = 'Enter your first and last name.');
        return;
      }
      if (_classStanding == null) {
        setState(() => _error = 'Choose Freshman or Upperclassman.');
        return;
      }
    }

    setState(() {
      _saving = true;
      _error = null;
    });

    final payload = <String, dynamic>{
      if (firstName.isNotEmpty) 'firstName': firstName,
      if (lastName.isNotEmpty) 'lastName': lastName,
      if (_classStanding != null) 'classStanding': _classStanding,
      'complete': complete,
    };
    if (widget.catalog.isAvailable && _housing.hasAny) {
      payload['housing'] = _housing.toJson();
    }

    try {
      await widget.onSave(payload);
    } catch (_) {
      if (mounted) {
        setState(() => _error = 'Could not save your profile. Try again.');
      }
    } finally {
      if (mounted) setState(() => _saving = false);
    }
  }
}
