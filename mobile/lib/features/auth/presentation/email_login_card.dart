import 'dart:async';

import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:findmyra_mobile/shared/models/auth_models.dart';
import 'package:findmyra_mobile/shared/widgets/auth_shell.dart';
import 'package:flutter/material.dart';

enum _EmailEntryIntent { login, registration }

class SchoolEmailLoginCard extends StatefulWidget {
  const SchoolEmailLoginCard({
    required this.isLoading,
    required this.onRequestCode,
    required this.onVerifyCode,
    this.resendCooldown = const Duration(seconds: 60),
    this.embedInShell = true,
    super.key,
  });

  final bool isLoading;
  final Future<EmailCodeChallenge> Function(String email) onRequestCode;
  final Future<void> Function(String challengeId, String email, String code)
      onVerifyCode;
  final Duration resendCooldown;

  /// When false, only the form body is returned (parent already provides
  /// [AuthShell]). Defaults to true for isolated/widget-test use.
  final bool embedInShell;

  @override
  State<SchoolEmailLoginCard> createState() => _SchoolEmailLoginCardState();
}

class _SchoolEmailLoginCardState extends State<SchoolEmailLoginCard> {
  final _emailController = TextEditingController();
  final _codeController = TextEditingController();
  EmailCodeChallenge? _challenge;
  String? _error;
  bool _submitting = false;
  Timer? _cooldownTimer;
  Timer? _expiryTimer;
  Duration _cooldownRemaining = Duration.zero;
  bool _codeExpired = false;
  _EmailEntryIntent _intent = _EmailEntryIntent.login;

  @override
  void dispose() {
    _cooldownTimer?.cancel();
    _expiryTimer?.cancel();
    _emailController.dispose();
    _codeController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final body = _buildBody(context);
    if (!widget.embedInShell) {
      return body;
    }
    return AuthShell(child: body);
  }

  Widget _buildBody(BuildContext context) {
    final waitingForCode = _challenge != null;
    final busy = widget.isLoading || _submitting;
    final canResend = _cooldownRemaining == Duration.zero;
    final theme = Theme.of(context);
    final isDark = theme.brightness == Brightness.dark;
    final headlineColor = isDark ? Colors.white : PittColors.deepNavy;
    final instructionColor =
        isDark ? Colors.white.withValues(alpha: 0.72) : PittColors.mutedInk;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          waitingForCode
              ? 'Check your email'
              : _intent == _EmailEntryIntent.login
                  ? 'Welcome'
                  : 'Create account',
          key: const Key('auth-entry-title'),
          style: theme.textTheme.headlineMedium?.copyWith(
            color: headlineColor,
            fontWeight: FontWeight.w800,
            letterSpacing: -0.6,
            height: 1.15,
          ),
        ),
        const SizedBox(height: 10),
        Text(
          waitingForCode
              ? 'Enter the 6-digit code we sent you.'
              : _intent == _EmailEntryIntent.login
                  ? 'Enter your university email to receive a one-time code.'
                  : 'Enter your university email to create your student account with a one-time code.',
          style: theme.textTheme.bodyLarge?.copyWith(
            color: instructionColor,
            height: 1.4,
          ),
        ),
        const SizedBox(height: 28),
        if (!waitingForCode)
          TextField(
            key: const Key('school-email-field'),
            controller: _emailController,
            enabled: !busy,
            keyboardType: TextInputType.emailAddress,
            autofillHints: const [AutofillHints.email],
            textInputAction: TextInputAction.done,
            style: theme.textTheme.bodyLarge,
            decoration: InputDecoration(
              labelText: 'University Email',
              hintText: '@pitt.edu',
              prefixIcon: Icon(
                Icons.mail_outline_rounded,
                color: isDark ? PittColors.sky : PittColors.navy,
              ),
            ),
            onSubmitted: busy ? null : (_) => _requestCode(),
          )
        else
          TextField(
            key: const Key('email-code-field'),
            controller: _codeController,
            enabled: !busy && !_codeExpired,
            keyboardType: TextInputType.number,
            autofillHints: const [AutofillHints.oneTimeCode],
            maxLength: 6,
            textInputAction: TextInputAction.done,
            style: theme.textTheme.bodyLarge,
            decoration: InputDecoration(
              labelText: '6-digit code',
              helperText: _helperText(),
              counterText: '',
              prefixIcon: Icon(
                Icons.pin_outlined,
                color: isDark ? PittColors.sky : PittColors.navy,
              ),
            ),
            onSubmitted: busy || _codeExpired ? null : (_) => _verifyCode(),
          ),
        if (_error != null) ...[
          const SizedBox(height: 10),
          Text(
            _error!,
            style: TextStyle(
              color: theme.colorScheme.error,
              fontWeight: FontWeight.w600,
            ),
          ),
        ],
        const SizedBox(height: 20),
        if (!waitingForCode) ...[
          SizedBox(
            width: double.infinity,
            height: 52,
            child: FilledButton(
              key: const Key('send-code-button'),
              style: FilledButton.styleFrom(
                backgroundColor: isDark ? PittColors.sky : PittColors.navy,
                foregroundColor:
                    isDark ? PittColors.darkCanvas : Colors.white,
                disabledBackgroundColor: PittColors.border,
                disabledForegroundColor: PittColors.mutedInk,
                shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(14),
                ),
              ),
              onPressed: busy ? null : _requestCode,
              child: Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  Text(
                    'Send Code',
                    style: theme.textTheme.labelLarge?.copyWith(
                      color: isDark ? PittColors.darkCanvas : Colors.white,
                      fontWeight: FontWeight.w700,
                    ),
                  ),
                  const SizedBox(width: 8),
                  Icon(
                    Icons.arrow_forward_rounded,
                    size: 20,
                    color: isDark ? PittColors.darkCanvas : Colors.white,
                  ),
                ],
              ),
            ),
          ),
          const SizedBox(height: 22),
          _OrDivider(color: instructionColor),
          const SizedBox(height: 22),
          if (_intent == _EmailEntryIntent.login)
            SizedBox(
              width: double.infinity,
              height: 52,
              child: OutlinedButton(
                key: const Key('create-account-button'),
                style: OutlinedButton.styleFrom(
                  foregroundColor: isDark ? PittColors.sky : PittColors.navy,
                  side: BorderSide(
                    color: isDark ? PittColors.sky : PittColors.navy,
                    width: 1.5,
                  ),
                  shape: RoundedRectangleBorder(
                    borderRadius: BorderRadius.circular(14),
                  ),
                ),
                onPressed: busy
                    ? null
                    : () => setState(() {
                          _intent = _EmailEntryIntent.registration;
                          _error = null;
                        }),
                child: const Text('Create Account'),
              ),
            )
          else
            TextButton(
              key: const Key('back-to-sign-in-button'),
              onPressed: busy
                  ? null
                  : () => setState(() {
                        _intent = _EmailEntryIntent.login;
                        _error = null;
                      }),
              child: Text(
                'Already have an account? Sign in',
                style: TextStyle(
                  color: isDark ? PittColors.sky : PittColors.navy,
                  fontWeight: FontWeight.w600,
                ),
              ),
            ),
        ] else ...[
          SizedBox(
            width: double.infinity,
            height: 52,
            child: FilledButton(
              key: const Key('verify-code-button'),
              style: FilledButton.styleFrom(
                backgroundColor: isDark ? PittColors.sky : PittColors.navy,
                foregroundColor:
                    isDark ? PittColors.darkCanvas : Colors.white,
                disabledBackgroundColor: PittColors.border,
                disabledForegroundColor: PittColors.mutedInk,
                shape: RoundedRectangleBorder(
                  borderRadius: BorderRadius.circular(14),
                ),
              ),
              onPressed: busy || _codeExpired ? null : _verifyCode,
              child: const Text('Verify code'),
            ),
          ),
          TextButton(
            onPressed: busy || !canResend ? null : _resendCode,
            child: Text(
              canResend
                  ? 'Resend code'
                  : 'Resend in ${_cooldownRemaining.inSeconds}s',
            ),
          ),
          TextButton(
            onPressed: busy
                ? null
                : () => setState(() {
                      _resetChallengeState();
                      _error = null;
                    }),
            child: const Text('Use a different email'),
          ),
        ],
      ],
    );
  }

  String _helperText() {
    final email = _emailController.text.trim();
    if (_codeExpired) {
      return 'That code expired. Request a new one.';
    }
    final expiresAt = _challenge?.expiresAt;
    if (expiresAt != null) {
      final local = expiresAt.toLocal();
      final stamped =
          '${local.hour.toString().padLeft(2, '0')}:${local.minute.toString().padLeft(2, '0')}';
      return 'Sent to $email · expires around $stamped';
    }
    return 'Sent to $email';
  }

  Future<void> _requestCode() async {
    final email = _emailController.text.trim();
    if (!email.contains('@') || email.endsWith('@') || email.startsWith('@')) {
      setState(() => _error = 'Enter a valid school email address.');
      return;
    }
    setState(() {
      _submitting = true;
      _error = null;
    });
    try {
      // Server classifies login vs registration; UI intent only changes copy.
      final challenge = await widget.onRequestCode(email);
      if (!mounted) return;
      setState(() {
        _challenge = challenge;
        _codeExpired = false;
        _codeController.clear();
      });
      _startCooldown();
      _watchExpiry(challenge.expiresAt);
    } catch (_) {
      if (mounted) setState(() => _error = 'Could not send a code. Try again.');
    } finally {
      if (mounted) setState(() => _submitting = false);
    }
  }

  Future<void> _resendCode() async {
    if (_cooldownRemaining > Duration.zero) return;
    await _requestCode();
  }

  Future<void> _verifyCode() async {
    final code = _codeController.text.trim();
    if (!RegExp(r'^\d{6}$').hasMatch(code)) {
      setState(() => _error = 'Enter the complete 6-digit code.');
      return;
    }
    if (_codeExpired) {
      setState(() => _error = 'That code expired. Request a new one.');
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

  void _startCooldown() {
    _cooldownTimer?.cancel();
    setState(() => _cooldownRemaining = widget.resendCooldown);
    _cooldownTimer = Timer.periodic(const Duration(seconds: 1), (timer) {
      if (!mounted) {
        timer.cancel();
        return;
      }
      final next = _cooldownRemaining - const Duration(seconds: 1);
      if (next <= Duration.zero) {
        timer.cancel();
        setState(() => _cooldownRemaining = Duration.zero);
      } else {
        setState(() => _cooldownRemaining = next);
      }
    });
  }

  void _watchExpiry(DateTime? expiresAt) {
    _expiryTimer?.cancel();
    if (expiresAt == null) return;
    final delay = expiresAt.difference(DateTime.now());
    if (delay <= Duration.zero) {
      setState(() => _codeExpired = true);
      return;
    }
    _expiryTimer = Timer(delay, () {
      if (mounted) setState(() => _codeExpired = true);
    });
  }

  void _resetChallengeState() {
    _cooldownTimer?.cancel();
    _expiryTimer?.cancel();
    _challenge = null;
    _codeController.clear();
    _cooldownRemaining = Duration.zero;
    _codeExpired = false;
  }
}

class _OrDivider extends StatelessWidget {
  const _OrDivider({required this.color});

  final Color color;

  @override
  Widget build(BuildContext context) {
    final line = color.withValues(alpha: 0.35);
    return Row(
      children: [
        Expanded(child: Divider(color: line, thickness: 1)),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: 14),
          child: Text(
            'OR',
            style: Theme.of(context).textTheme.labelMedium?.copyWith(
                  color: color,
                  fontWeight: FontWeight.w700,
                  letterSpacing: 0.8,
                ),
          ),
        ),
        Expanded(child: Divider(color: line, thickness: 1)),
      ],
    );
  }
}
