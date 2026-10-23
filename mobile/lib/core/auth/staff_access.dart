import 'package:findmyra_mobile/shared/models/auth_models.dart';

/// Owner-only administration (user directory, account creation/editing).
/// Deliberately keyed on [CurrentUser.isOwner], not on the HousingAdmin role.
bool canManageUsers(CurrentUser? user) => user != null && user.isOwner;

/// Housing confirmation queue: RA (section), RD (hall), or owner (global).
/// A non-owner HousingAdmin does not get access.
bool canConfirmHousing(CurrentUser? user) =>
    user != null && (user.isOwner || user.role == 'RA' || user.role == 'RD');
