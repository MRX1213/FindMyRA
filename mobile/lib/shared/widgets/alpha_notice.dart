import 'package:findmyra_mobile/shared/widgets/pitt_widgets.dart';
import 'package:flutter/material.dart';

/// Non-official alpha testing label with a short privacy/consent note.
class AlphaTestingNotice extends StatelessWidget {
  const AlphaTestingNotice({super.key});

  @override
  Widget build(BuildContext context) {
    return const PittInfoBanner(
      icon: Icons.science_outlined,
      title: 'Alpha testing — not official',
      body:
          'FindMyRA is an alpha test and is not approved by the university. '
          'Your name, email, and housing details are used only to test '
          'requests and messaging. By signing in you agree to take part in '
          'this test.',
      gold: true,
    );
  }
}
