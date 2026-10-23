import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

/// Shared white/off-white auth canvas with FindMyRA wordmark and typographic
/// university branding. No seal artwork — typography only.
class AuthShell extends StatelessWidget {
  const AuthShell({
    super.key,
    required this.child,
    this.footer,
    this.maxContentWidth = 440,
  });

  final Widget child;
  final Widget? footer;
  final double maxContentWidth;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final isDark = theme.brightness == Brightness.dark;
    final canvas = isDark ? PittColors.darkCanvas : Colors.white;
    final overlay = isDark
        ? SystemUiOverlayStyle.light.copyWith(statusBarColor: Colors.transparent)
        : SystemUiOverlayStyle.dark.copyWith(statusBarColor: Colors.transparent);

    return AnnotatedRegion<SystemUiOverlayStyle>(
      value: overlay,
      child: Scaffold(
        backgroundColor: canvas,
        body: SafeArea(
          child: Column(
            children: [
              Expanded(
                child: LayoutBuilder(
                  builder: (context, constraints) {
                    final horizontal = constraints.maxWidth >= 600 ? 32.0 : 24.0;
                    return SingleChildScrollView(
                      padding: EdgeInsets.fromLTRB(
                        horizontal,
                        12,
                        horizontal,
                        24,
                      ),
                      keyboardDismissBehavior:
                          ScrollViewKeyboardDismissBehavior.onDrag,
                      child: ConstrainedBox(
                        constraints: BoxConstraints(
                          minHeight: constraints.maxHeight - 36,
                        ),
                        child: Align(
                          alignment: Alignment.topCenter,
                          child: ConstrainedBox(
                            constraints:
                                BoxConstraints(maxWidth: maxContentWidth),
                            child: Column(
                              crossAxisAlignment: CrossAxisAlignment.stretch,
                              children: [
                                const AuthBrandHeader(),
                                const SizedBox(height: 40),
                                child,
                              ],
                            ),
                          ),
                        ),
                      ),
                    );
                  },
                ),
              ),
              if (footer != null) footer!,
            ],
          ),
        ),
      ),
    );
  }
}

class AuthBrandHeader extends StatelessWidget {
  const AuthBrandHeader({super.key});

  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final universityColor =
        isDark ? Colors.white.withValues(alpha: 0.82) : PittColors.mutedInk;

    return Semantics(
      header: true,
      label: 'FindMyRA, University of Pittsburgh Bradford',
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Expanded(child: FindMyRaWordmark()),
          const SizedBox(width: 12),
          Flexible(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                Text(
                  'University of Pittsburgh',
                  textAlign: TextAlign.right,
                  style: TextStyle(
                    color: universityColor,
                    fontSize: 12,
                    fontWeight: FontWeight.w600,
                    height: 1.2,
                    letterSpacing: 0.1,
                  ),
                ),
                Text(
                  'Bradford',
                  textAlign: TextAlign.right,
                  style: TextStyle(
                    color: universityColor,
                    fontSize: 12,
                    fontWeight: FontWeight.w500,
                    height: 1.2,
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class FindMyRaWordmark extends StatelessWidget {
  const FindMyRaWordmark({super.key, this.fontSize = 22});

  final double fontSize;

  @override
  Widget build(BuildContext context) {
    final isDark = Theme.of(context).brightness == Brightness.dark;
    final findMyColor = isDark ? PittColors.sky : PittColors.navy;

    return Text.rich(
      TextSpan(
        style: TextStyle(
          fontSize: fontSize,
          fontWeight: FontWeight.w800,
          letterSpacing: -0.4,
          height: 1.1,
        ),
        children: [
          TextSpan(text: 'FindMy', style: TextStyle(color: findMyColor)),
          const TextSpan(text: 'RA', style: TextStyle(color: PittColors.gold)),
        ],
      ),
    );
  }
}
