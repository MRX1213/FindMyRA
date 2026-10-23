namespace HousingApp.Application.Options;

/// <summary>
/// Server-side confirmation permissions. Secure defaults allow RA, RD, and owner.
/// Disabling owner confirmation does not disable owner account management.
/// </summary>
public sealed class HousingConfirmationOptions
{
    public const string SectionName = "HousingConfirmation";

    public bool AllowRa { get; set; } = true;
    public bool AllowRd { get; set; } = true;
    public bool AllowOwner { get; set; } = true;
}
