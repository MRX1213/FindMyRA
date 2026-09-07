import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:flutter/material.dart';

class SchoolEmailLoginCard extends StatefulWidget {
  const SchoolEmailLoginCard({
    required this.isLoading,
    required this.onRequestCode,
    required this.onVerifyCode,
    super.key,
  });

  final bool isLoading;
  final Future<EmailCodeChallenge> Function(String email) onRequestCode;
  final Future<void> Function(String challengeId, String email, String code)
      onVerifyCode;

  @override
  State<SchoolEmailLoginCard> createState() => _SchoolEmailLoginCardState();
}

class _SchoolEmailLoginCardState extends State<SchoolEmailLoginCard> {
  final _emailController = TextEditingController();
  final _codeController = TextEditingController();
  EmailCodeChallenge? _challenge;
  String? _error;
  bool _submitting = false;

  @override
  void dispose() {
    _emailController.dispose();
    _codeController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final waitingForCode = _challenge != null;
    final busy = widget.isLoading || _submitting;
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text('Sign in with school email',
                style: Theme.of(context).textTheme.titleLarge),
            const SizedBox(height: 6),
            Text(waitingForCode
                ? 'Enter your 6-digit code'
                : 'We will email a one-time code to your school address.'),
            const SizedBox(height: 14),
            if (!waitingForCode)
              TextField(
                key: const Key('school-email-field'),
                controller: _emailController,
                enabled: !busy,
                keyboardType: TextInputType.emailAddress,
                autofillHints: const [AutofillHints.email],
                textInputAction: TextInputAction.done,
                decoration: const InputDecoration(
                  labelText: 'School email',
                  prefixIcon: Icon(Icons.alternate_email),
                ),
                onSubmitted: busy ? null : (_) => _requestCode(),
              )
            else
              TextField(
                key: const Key('email-code-field'),
                controller: _codeController,
                enabled: !busy,
                keyboardType: TextInputType.number,
                autofillHints: const [AutofillHints.oneTimeCode],
                maxLength: 6,
                textInputAction: TextInputAction.done,
                decoration: InputDecoration(
                  labelText: '6-digit code',
                  helperText: 'Sent to ${_emailController.text.trim()}',
                ),
                onSubmitted: busy ? null : (_) => _verifyCode(),
              ),
            if (_error != null) ...[
              const SizedBox(height: 8),
              Text(_error!,
                  style: TextStyle(color: Theme.of(context).colorScheme.error)),
            ],
            const SizedBox(height: 12),
            FilledButton(
              onPressed: busy
                  ? null
                  : waitingForCode
                      ? _verifyCode
                      : _requestCode,
              child: Text(waitingForCode ? 'Sign in' : 'Email me a code'),
            ),
            if (waitingForCode)
              TextButton(
                onPressed: busy
                    ? null
                    : () => setState(() {
                          _challenge = null;
                          _codeController.clear();
                          _error = null;
                        }),
                child: const Text('Use a different email'),
              ),
          ],
        ),
      ),
    );
  }

  Future<void> _requestCode() async {
    final email = _emailController.text.trim();
    if (!email.contains('@')) {
      setState(() => _error = 'Enter a valid school email address.');
      return;
    }
    setState(() {
      _submitting = true;
      _error = null;
    });
    try {
      final challenge = await widget.onRequestCode(email);
      if (mounted) setState(() => _challenge = challenge);
    } catch (_) {
      if (mounted) setState(() => _error = 'Could not send a code. Try again.');
    } finally {
      if (mounted) setState(() => _submitting = false);
    }
  }

  Future<void> _verifyCode() async {
    final code = _codeController.text.trim();
    if (!RegExp(r'^\d{6}$').hasMatch(code)) {
      setState(() => _error = 'Enter the complete 6-digit code.');
      return;
    }
    setState(() {
      _submitting = true;
      _error = null;
    });
    try {
      await widget.onVerifyCode(
          _challenge!.challengeId, _emailController.text.trim(), code);
    } catch (_) {
      if (mounted) setState(() => _error = 'That code is invalid or expired.');
    } finally {
      if (mounted) setState(() => _submitting = false);
    }
  }
}
