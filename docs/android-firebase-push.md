# Android Firebase client / push

## Build and opt in

- Permanent Android identity: `org.findmyra.app` (namespace, application ID and Kotlin activity).
- Place the downloaded Firebase **Android client** config at `mobile/android/app/google-services.json`. It is ignored by Git; do not print its keys or substitute a service-account file. This checkout's file targets `org-findmyra-app` / `org.findmyra.app`.
- The Kotlin Gradle Google services plugin processes that file into native resources. No generated Dart keys or Firebase CLI/cloud changes are necessary. If absent, Gradle skips processing and the runtime fails closed without crashing.
- Android client setup defaults on; `--dart-define=FIREBASE_PUSH_ENABLED=false` is the explicit client kill switch. Startup initializes the default app once, checks existing OS permission, and does **not** prompt. In Profile → Notifications → **Enable notifications**, request OS permission and register the device for the signed-in account. Denied permission can be changed in Android app settings; resuming retries registration without prompting.
- Android minSdk is at least 24, required by the pinned FlutterFire versions. Dependencies are pinned to `firebase_core: 5.1.0`, `firebase_messaging: 17.0.1`; the checked Flutter SDK is 3.47.7 / Dart 3.13.5. FlutterFire owns the native Firebase BoM; do not add an independent conflicting one.

From `mobile/`:

```bash
flutter analyze
flutter test
flutter build apk --debug --dart-define=API_BASE_URL=https://api.findmyra.org
```

Output: `mobile/build/app/outputs/flutter-apk/app-debug.apk`. Building is not installation; changing from `com.example.findmyra_mobile` creates a separate install/storage. Never clear or uninstall the old application implicitly. Release signing remains a separate task.

## Lifecycle and privacy

- Authentication/bootstrap and resume register the current private FCM registration token only after local auth succeeds. Refresh events update the authenticated device registration. The token is not shown in UI or logs.
- Before replacing stored credentials or signing out, drain prior registration work, unlink the old account's device using its still-present access token, disable FCM auto-init and delete its token. This also protects logout when network unlink fails (best-effort); offline provider revocation is not guaranteed until connectivity returns.
- Foreground messages signal the in-app flow without displaying a duplicate local OS banner. Android/FCM displays the server's notification payload in background/terminated states. A top-level retained background handler never navigates, logs payloads or re-registers a user.
- Background taps and terminated initial messages use allowlisted shell routes and an auth gate. A cold-start tap is held until bootstrap completes; logout clears it. API authorization still controls actual resource reads.
- Notification copy constants match the required generic bodies, with no names, chat text or housing details. The unchanged backend is the actual payload source.
- iOS is **disabled** without complete real Firebase iOS options and bundle ID. This task adds no invented iOS project, bundle ID, APNs key or signing setup. Web/desktop push stays disabled.

## Registration-token compatibility (not FID migration)

Current Firebase guidance introduces FID `register()` / `onRegistered` APIs and explicitly co-supports legacy registration tokens. The existing server uses FirebaseAdmin **3.7.0** and `Message.Token`. Therefore this client deliberately uses `getToken`, `onTokenRefresh` and `deleteToken`; narrow deprecation ignores explain that contract. Do **not** upload an installation ID into the server's token field. Migrating to FID requires an independently reviewed backend/Admin-SDK + stored-registration/send-contract upgrade.

References checked:
- https://firebase.google.com/docs/flutter/setup
- https://firebase.google.com/docs/cloud-messaging/flutter/client
- https://firebase.google.com/docs/cloud-messaging/flutter/receive
- https://firebase.google.com/docs/cloud-messaging/manage-tokens
- https://firebase.google.com/docs/android/google-services-plugin-and-file
- https://pub.dev/packages/firebase_core/changelog
- https://pub.dev/packages/firebase_messaging/changelog

## Remaining operator steps / non-claims

The Android client JSON is **not** an Admin SDK credential. The operator still needs separately authorized server-side service-account configuration, correct project and enabled delivery settings. Never bundle that private file in Flutter/Android or print/read it for client setup. No server configuration, deployment, messages, emails or cloud resources were changed here.

Automated tests and an APK build do not verify real Firebase token exchange, live server registration, APNs, a physical-device permission prompt or end-to-end OS delivery. Those require a separately authorized installation/login and controlled delivery test after server credentials are configured. Do not claim physical delivery until measured.
