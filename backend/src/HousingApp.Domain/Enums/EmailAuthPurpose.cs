namespace HousingApp.Domain.Enums;

/// <summary>
/// Server-classified purpose for an email-code challenge.
/// Bound at request time after email normalization and account lookup.
/// </summary>
public enum EmailAuthPurpose
{
    Login = 0,
    Registration = 1
}
