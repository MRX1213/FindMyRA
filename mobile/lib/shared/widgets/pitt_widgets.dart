import 'package:findmyra_mobile/core/theme/pitt_colors.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

class PittBrandMark extends StatelessWidget {
  const PittBrandMark({super.key, this.compact = false});

  final bool compact;

  @override
  Widget build(BuildContext context) {
    return Semantics(
      label: 'Pitt',
      image: true,
      child: Container(
        width: compact ? 52 : 62,
        height: compact ? 52 : 62,
        alignment: Alignment.center,
        decoration: BoxDecoration(
          color: PittColors.gold,
          borderRadius: BorderRadius.circular(compact ? 16 : 20),
          border: Border.all(color: Colors.white.withValues(alpha: 0.45)),
          boxShadow: [
            BoxShadow(
              color: Colors.black.withValues(alpha: 0.16),
              blurRadius: 18,
              offset: const Offset(0, 8),
            ),
          ],
        ),
        child: Text(
          'PITT',
          style: TextStyle(
            color: PittColors.deepNavy,
            fontSize: compact ? 14 : 17,
            fontWeight: FontWeight.w900,
            letterSpacing: -0.4,
          ),
        ),
      ),
    );
  }
}

class PittHeroHeader extends StatelessWidget {
  const PittHeroHeader({
    super.key,
    required this.eyebrow,
    required this.title,
    required this.subtitle,
    this.trailing,
    this.padding = const EdgeInsets.fromLTRB(20, 24, 20, 26),
  });

  final String eyebrow;
  final String title;
  final String subtitle;
  final Widget? trailing;
  final EdgeInsetsGeometry padding;

  @override
  Widget build(BuildContext context) {
    final textTheme = Theme.of(context).textTheme;
    final safePadding = padding.add(
      EdgeInsets.only(top: MediaQuery.paddingOf(context).top),
    );
    return AnnotatedRegion<SystemUiOverlayStyle>(
      value: SystemUiOverlayStyle.light.copyWith(
        statusBarColor: Colors.transparent,
      ),
      child: ClipRRect(
        borderRadius: const BorderRadius.vertical(bottom: Radius.circular(28)),
        child: ColoredBox(
          color: PittColors.deepNavy,
          child: Stack(
            children: [
              const Positioned(
                right: -42,
                top: -58,
                child: _HeroOrb(size: 150, color: PittColors.navy),
              ),
              Positioned(
                right: 66,
                bottom: -38,
                child: _HeroOrb(
                  size: 92,
                  color: PittColors.gold.withValues(alpha: 0.14),
                ),
              ),
              Padding(
                padding: safePadding,
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.center,
                  children: [
                    Expanded(
                      child: Column(
                        mainAxisSize: MainAxisSize.min,
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            eyebrow.toUpperCase(),
                            style: textTheme.labelMedium?.copyWith(
                              color: PittColors.gold,
                              fontWeight: FontWeight.w800,
                              letterSpacing: 1.2,
                            ),
                          ),
                          const SizedBox(height: 10),
                          Text(
                            title,
                            style: textTheme.headlineSmall?.copyWith(
                              color: Colors.white,
                              fontWeight: FontWeight.w800,
                            ),
                          ),
                          const SizedBox(height: 5),
                          Text(
                            subtitle,
                            style: textTheme.bodyMedium?.copyWith(
                              color: Colors.white.withValues(alpha: 0.78),
                              height: 1.35,
                            ),
                          ),
                        ],
                      ),
                    ),
                    const SizedBox(width: 16),
                    trailing ?? const PittBrandMark(),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _HeroOrb extends StatelessWidget {
  const _HeroOrb({required this.size, required this.color});

  final double size;
  final Color color;

  @override
  Widget build(BuildContext context) {
    return IgnorePointer(
      child: Container(
        width: size,
        height: size,
        decoration: BoxDecoration(color: color, shape: BoxShape.circle),
      ),
    );
  }
}

class PittSectionHeader extends StatelessWidget {
  const PittSectionHeader({
    super.key,
    required this.title,
    this.subtitle,
    this.action,
  });

  final String title;
  final String? subtitle;
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.end,
      children: [
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(title, style: Theme.of(context).textTheme.titleLarge),
              if (subtitle != null) ...[
                const SizedBox(height: 3),
                Text(
                  subtitle!,
                  style: Theme.of(context).textTheme.bodyMedium?.copyWith(
                        color: Theme.of(context)
                            .colorScheme
                            .onSurface
                            .withValues(alpha: 0.66),
                      ),
                ),
              ],
            ],
          ),
        ),
        if (action != null) ...[const SizedBox(width: 12), action!],
      ],
    );
  }
}

class PittInfoBanner extends StatelessWidget {
  const PittInfoBanner({
    super.key,
    required this.icon,
    required this.title,
    required this.body,
    this.gold = false,
  });

  final IconData icon;
  final String title;
  final String body;
  final bool gold;

  @override
  Widget build(BuildContext context) {
    final background = gold ? PittColors.paleGold : PittColors.paleBlue;
    final foreground = PittColors.deepNavy;
    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(18),
        border: Border.all(
          color: gold
              ? PittColors.gold.withValues(alpha: 0.45)
              : PittColors.navy.withValues(alpha: 0.12),
        ),
      ),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Container(
            width: 42,
            height: 42,
            decoration: BoxDecoration(
              color: gold ? PittColors.gold : Colors.white,
              borderRadius: BorderRadius.circular(13),
            ),
            child: Icon(icon, color: foreground, size: 22),
          ),
          const SizedBox(width: 12),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  title,
                  style: Theme.of(context).textTheme.titleSmall?.copyWith(
                        color: foreground,
                        fontWeight: FontWeight.w800,
                      ),
                ),
                const SizedBox(height: 3),
                Text(
                  body,
                  style: Theme.of(context).textTheme.bodySmall?.copyWith(
                        color: foreground.withValues(alpha: 0.78),
                        height: 1.35,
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

class PittStatusPill extends StatelessWidget {
  const PittStatusPill({super.key, required this.label});

  final String label;

  @override
  Widget build(BuildContext context) {
    final normalized = label.toLowerCase();
    final (background, foreground) = switch (normalized) {
      'approved' || 'completed' || 'resolved' => (
          const Color(0xFFDDF4E8),
          PittColors.success
        ),
      'declined' || 'cancelled' || 'rejected' => (
          const Color(0xFFFDE7E5),
          PittColors.danger
        ),
      'pending' || 'submitted' || 'open' => (
          PittColors.paleGold,
          PittColors.warning
        ),
      _ => (PittColors.paleBlue, PittColors.navy),
    };

    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 6),
      decoration: BoxDecoration(
        color: background,
        borderRadius: BorderRadius.circular(999),
      ),
      child: Text(
        label,
        style: Theme.of(context).textTheme.labelSmall?.copyWith(
              color: foreground,
              fontWeight: FontWeight.w800,
            ),
      ),
    );
  }
}

class PittInitialsAvatar extends StatelessWidget {
  const PittInitialsAvatar({
    super.key,
    required this.label,
    this.size = 48,
    this.inverted = false,
  });

  final String label;
  final double size;
  final bool inverted;

  @override
  Widget build(BuildContext context) {
    final words = label.trim().split(RegExp(r'\s+'));
    final initials = words
        .where((word) => word.isNotEmpty)
        .take(2)
        .map((word) => word[0].toUpperCase())
        .join();
    return Container(
      width: size,
      height: size,
      alignment: Alignment.center,
      decoration: BoxDecoration(
        color: inverted ? PittColors.gold : PittColors.paleBlue,
        borderRadius: BorderRadius.circular(size * 0.32),
      ),
      child: Text(
        initials.isEmpty ? 'P' : initials,
        style: TextStyle(
          color: PittColors.deepNavy,
          fontSize: size * 0.34,
          fontWeight: FontWeight.w900,
        ),
      ),
    );
  }
}
