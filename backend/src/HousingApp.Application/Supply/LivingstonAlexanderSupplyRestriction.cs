namespace HousingApp.Application.Supply;

/// <summary>
/// Livingston-Alexander (stable catalog code <c>livingston-alexander</c>) residents
/// cannot order toilet paper because of community bathrooms. Other buildings unchanged.
/// Toilet paper is identified by its stable catalog item id, not display text.
/// </summary>
public static class LivingstonAlexanderSupplyRestriction
{
    public const string HouseCode = "livingston-alexander";

    /// <summary>
    /// Stable supply catalog id for toilet paper (matches development seed fixtures).
    /// </summary>
    public static readonly Guid ToiletPaperItemId =
        Guid.Parse("55555555-5555-5555-5555-555555555501");

    public const string RestrictedItemErrorCode = "SUPPLY_ITEM_NOT_AVAILABLE_FOR_HOUSING";

    public const string RestrictedItemErrorMessage =
        "Toilet paper is not available to order for Livingston Alexander housing (community bathrooms).";

    /// <summary>
    /// Longer needles first so compound hall names resolve unambiguously.
    /// </summary>
    private static readonly (string Needle, string Code)[] HallNameMatchers =
    [
        ("Livingston Alexander", HouseCode),
        ("Howard L. Fesenmyer", "fesermayer"),
        ("Reed Coit", "reed-coit"),
        ("Fesermayer", "fesermayer"),
        ("Fesenmyer", "fesermayer"),
        ("Fezermayer", "fesermayer"),
        ("Faulkner", "faulkner"),
        ("Hemingway", "hemingway"),
        ("Melville", "melville"),
        ("Baldwin", "baldwin"),
        ("Cather", "cather"),
        ("Elliot", "elliot"),
        ("Stein", "stein"),
        ("Fitz", "fitz"),
        ("Rice", "rice"),
        ("Dorn", "dorn")
    ];

    public static bool IsRestrictedHouseCode(string? houseCode) =>
        !string.IsNullOrWhiteSpace(houseCode) &&
        string.Equals(houseCode.Trim(), HouseCode, StringComparison.OrdinalIgnoreCase);

    public static bool IsToiletPaperItem(Guid supplyItemId) =>
        supplyItemId == ToiletPaperItemId;

    public static bool IsToiletPaperRestricted(string? effectiveHouseCode) =>
        IsRestrictedHouseCode(effectiveHouseCode);

    /// <summary>
    /// Trusted active assignment house code wins over self-report.
    /// Self-report is used only when there is no trusted assignment (restrictive policy).
    /// </summary>
    public static string? ResolveEffectiveHouseCode(
        string? trustedAssignmentHouseCode,
        string? selfReportedHouseCode)
    {
        if (!string.IsNullOrWhiteSpace(trustedAssignmentHouseCode))
        {
            return trustedAssignmentHouseCode.Trim();
        }

        return string.IsNullOrWhiteSpace(selfReportedHouseCode)
            ? null
            : selfReportedHouseCode.Trim();
    }

    public static string? TryResolveHouseCodeFromResidenceHallName(string? residenceHallName)
    {
        if (string.IsNullOrWhiteSpace(residenceHallName))
        {
            return null;
        }

        foreach (var (needle, code) in HallNameMatchers)
        {
            if (residenceHallName.Contains(needle, StringComparison.OrdinalIgnoreCase))
            {
                return code;
            }
        }

        return null;
    }

    public static IReadOnlySet<Guid> RestrictedSupplyItemIdsForHouse(string? effectiveHouseCode) =>
        IsToiletPaperRestricted(effectiveHouseCode)
            ? new HashSet<Guid> { ToiletPaperItemId }
            : new HashSet<Guid>();
}
