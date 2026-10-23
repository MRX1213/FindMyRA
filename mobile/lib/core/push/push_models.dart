/// Privacy-safe notification bodies shared with the API (`NotificationCopy`).
/// Server is source of truth for delivery; these constants guard client tests only.
class NotificationCopyTexts {
  static const chatBody = 'You have new message';
  static const supplySubmittedBody = 'you have a new request';
  static const supplyFulfilledBody = 'Your request was fulfilled';

  static const chatTitle = 'New message';
  static const supplySubmittedTitle = 'New request';
  static const supplyFulfilledTitle = 'Request update';
}

class PushRegistrationResult {
  const PushRegistrationResult({
    required this.registered,
    required this.pushDeliveryEnabled,
    this.setupStatus,
  });

  final bool registered;
  final bool pushDeliveryEnabled;
  final String? setupStatus;

  factory PushRegistrationResult.fromJson(Map<String, dynamic> json) {
    return PushRegistrationResult(
      registered: json['registered'] as bool? ?? false,
      pushDeliveryEnabled: json['pushDeliveryEnabled'] as bool? ?? false,
      setupStatus: json['setupStatus'] as String?,
    );
  }
}

class PushSetupState {
  const PushSetupState({
    required this.isClientConfigured,
    required this.isActive,
    this.statusMessage =
        'Push messaging is disabled until Firebase client config is supplied.',
  });

  final bool isClientConfigured;
  final bool isActive;
  final String statusMessage;

  static const disabled = PushSetupState(
    isClientConfigured: false,
    isActive: false,
  );
}
