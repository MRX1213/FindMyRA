import 'package:findmyra_mobile/core/network/api_failure.dart';
import 'package:findmyra_mobile/features/admin/data/admin_user_models.dart';
import 'package:findmyra_mobile/features/admin/data/admin_user_providers.dart';
import 'package:findmyra_mobile/features/admin/data/student_account_models.dart';
import 'package:findmyra_mobile/features/admin/data/student_account_providers.dart';
import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

/// Create (when [user] is null) or edit a Student/RA/RD account. Owner only.
class AdminUserFormScreen extends ConsumerStatefulWidget {
  const AdminUserFormScreen({super.key, this.user});

  final AdminUserSummary? user;

  @override
  ConsumerState<AdminUserFormScreen> createState() =>
      _AdminUserFormScreenState();
}

class _AdminUserFormScreenState extends ConsumerState<AdminUserFormScreen> {
  final _formKey = GlobalKey<FormState>();
  late final _nameController =
      TextEditingController(text: widget.user?.displayName ?? '');
  final _emailController = TextEditingController();
  final _firstNameController = TextEditingController();
  final _lastNameController = TextEditingController();
  late String _role = widget.user?.role ?? 'Student';
  late bool _isActive = widget.user?.isActive ?? true;
  String? _sectionId;
  String? _hallId;
  bool _isSubmitting = false;

  bool get _isEdit => widget.user != null;
  bool get _isOwnerAccount => widget.user?.isOwner ?? false;
  bool get _roleChanged => _isEdit && _role != widget.user!.role;
  bool get _activeChanged => _isEdit && _isActive != widget.user!.isActive;
  bool get _placementChanged => _sectionId != null || _hallId != null;
  bool get _needsHall => _role == 'RD';

  @override
  void dispose() {
    _nameController.dispose();
    _emailController.dispose();
    _firstNameController.dispose();
    _lastNameController.dispose();
    super.dispose();
  }

  List<String> get _roleChoices => {
        if (_isEdit) widget.user!.role,
        ...adminAssignableRoles,
      }.toList();

  Future<bool> _confirmSensitive() async {
    final changes = <String>[
      if (_roleChanged)
        'Role: ${adminRoleLabel(widget.user!.role)} → ${adminRoleLabel(_role)}',
      if (_activeChanged)
        _isActive ? 'Account will be reactivated.' : 'Account will be deactivated and cannot sign in.',
      if (_placementChanged) 'Housing placement will change.',
    ];
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Confirm sensitive change'),
        content: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Text('These changes affect ${widget.user!.displayName}’s access:'),
            const SizedBox(height: 8),
            for (final change in changes) Text('• $change'),
          ],
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(dialogContext).pop(false),
            child: const Text('Cancel'),
          ),
          FilledButton(
            onPressed: () => Navigator.of(dialogContext).pop(true),
            child: const Text('Confirm changes'),
          ),
        ],
      ),
    );
    return confirmed == true;
  }

  Future<void> _submit() async {
    if (!_formKey.currentState!.validate()) return;
    final repository = ref.read(adminUserRepositoryProvider);
    setState(() => _isSubmitting = true);
    try {
      if (_isEdit) {
        final sensitive = _roleChanged || _activeChanged || _placementChanged;
        if (sensitive && !await _confirmSensitive()) return;
        final name = _nameController.text.trim();
        await repository.updateUser(
          widget.user!.id,
          displayName: name == widget.user!.displayName ? null : name,
          role: _roleChanged ? _role : null,
          isActive: _activeChanged ? _isActive : null,
          sectionId: _needsHall ? null : _sectionId,
          residenceHallId: _needsHall ? _hallId : null,
          confirmSensitiveChange: sensitive,
        );
      } else {
        await repository.createUser(
          email: _emailController.text,
          displayName: _nameController.text,
          role: _role,
          sectionId: _needsHall ? null : _sectionId,
          residenceHallId: _needsHall ? _hallId : null,
          firstName: _firstNameController.text,
          lastName: _lastNameController.text,
        );
      }
      if (!mounted) return;
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(
        content: Text(_isEdit ? 'User updated.' : 'User created.'),
      ));
      Navigator.of(context).pop(true);
    } catch (error) {
      if (!mounted) return;
      final message = error is ApiFailure
          ? error.message
          : 'Could not save the user. Please try again.';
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
      appBar: AppBar(title: Text(_isEdit ? 'Edit user' : 'Create user')),
      body: placements.when(
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (_, __) => Center(
          child: FilledButton.icon(
            onPressed: () => ref.invalidate(studentPlacementOptionsProvider),
            icon: const Icon(Icons.refresh),
            label: const Text('Reload placements'),
          ),
        ),
        data: _buildForm,
      ),
    );
  }

  Widget _buildForm(List<StudentPlacementOption> options) {
    final halls = <String, String>{
      for (final option in options) option.residenceHallId: option.residenceHallName,
    };
    final placementRequired = !_isEdit || _roleChanged;

    return Form(
      key: _formKey,
      child: ListView(
        padding: const EdgeInsets.fromLTRB(16, 18, 16, 32),
        children: [
          if (_isOwnerAccount)
            const Padding(
              padding: EdgeInsets.only(bottom: 16),
              child: PittInfoBanner(
                icon: Icons.verified_user_outlined,
                title: 'Owner account',
                body:
                    'Role and active status of the owner cannot be changed here.',
              ),
            ),
          if (_isEdit)
            Padding(
              padding: const EdgeInsets.only(bottom: 12),
              child: Text(widget.user!.email,
                  style: Theme.of(context).textTheme.bodyMedium),
            ),
          TextFormField(
            controller: _nameController,
            textCapitalization: TextCapitalization.words,
            decoration: const InputDecoration(labelText: 'Display name'),
            validator: (value) => value == null || value.trim().length < 2
                ? 'Enter a display name.'
                : null,
          ),
          if (!_isEdit) ...[
            const SizedBox(height: 12),
            TextFormField(
              controller: _emailController,
              keyboardType: TextInputType.emailAddress,
              decoration: const InputDecoration(labelText: 'University email'),
              validator: (value) => value == null || !value.contains('@')
                  ? 'Enter a valid university email.'
                  : null,
            ),
            const SizedBox(height: 12),
            TextFormField(
              controller: _firstNameController,
              textCapitalization: TextCapitalization.words,
              decoration:
                  const InputDecoration(labelText: 'First name (optional)'),
            ),
            const SizedBox(height: 12),
            TextFormField(
              controller: _lastNameController,
              textCapitalization: TextCapitalization.words,
              decoration:
                  const InputDecoration(labelText: 'Last name (optional)'),
            ),
          ],
          const SizedBox(height: 12),
          DropdownButtonFormField<String>(
            key: ValueKey('role-$_role'),
            initialValue: _role,
            decoration: const InputDecoration(labelText: 'Role'),
            items: [
              for (final role in _roleChoices)
                DropdownMenuItem(
                  value: role,
                  enabled: adminAssignableRoles.contains(role),
                  child: Text(adminRoleLabel(role)),
                ),
            ],
            onChanged: _isOwnerAccount
                ? null
                : (value) {
                    if (value == null) return;
                    setState(() {
                      _role = value;
                      _sectionId = null;
                      _hallId = null;
                    });
                  },
          ),
          if (_isEdit) ...[
            const SizedBox(height: 4),
            SwitchListTile(
              contentPadding: EdgeInsets.zero,
              title: const Text('Account active'),
              value: _isActive,
              onChanged: _isOwnerAccount
                  ? null
                  : (value) => setState(() => _isActive = value),
            ),
          ],
          const SizedBox(height: 16),
          Text(_needsHall ? 'Residence hall' : 'Housing placement',
              style: Theme.of(context).textTheme.titleMedium),
          const SizedBox(height: 8),
          if (_needsHall)
            DropdownButtonFormField<String>(
              key: const ValueKey('hall-picker'),
              initialValue: _hallId,
              isExpanded: true,
              decoration: InputDecoration(
                labelText: 'Residence hall',
                helperText: _isEdit && !_roleChanged
                    ? 'Leave unchanged to keep the current hall.'
                    : null,
              ),
              items: [
                for (final entry in halls.entries)
                  DropdownMenuItem(value: entry.key, child: Text(entry.value)),
              ],
              onChanged: (value) => setState(() => _hallId = value),
              validator: (value) => placementRequired && value == null
                  ? 'Choose a residence hall.'
                  : null,
            )
          else
            DropdownButtonFormField<String>(
              key: const ValueKey('section-picker'),
              initialValue: _sectionId,
              isExpanded: true,
              decoration: InputDecoration(
                labelText: 'Hall and section',
                helperText: _isEdit && !_roleChanged
                    ? 'Leave unchanged to keep the current section.'
                    : null,
              ),
              items: [
                for (final option in options)
                  DropdownMenuItem(
                    value: option.sectionId,
                    child: Text(option.label, overflow: TextOverflow.ellipsis),
                  ),
              ],
              onChanged: (value) => setState(() => _sectionId = value),
              validator: (value) => placementRequired && value == null
                  ? 'Choose a section.'
                  : null,
            ),
          const SizedBox(height: 24),
          FilledButton.icon(
            onPressed: _isSubmitting ? null : _submit,
            icon: _isSubmitting
                ? const SizedBox.square(
                    dimension: 18,
                    child: CircularProgressIndicator(strokeWidth: 2),
                  )
                : Icon(_isEdit ? Icons.save_outlined : Icons.person_add_alt_1),
            label: Text(_isEdit ? 'Save changes' : 'Create user'),
          ),
        ],
      ),
    );
  }
}
