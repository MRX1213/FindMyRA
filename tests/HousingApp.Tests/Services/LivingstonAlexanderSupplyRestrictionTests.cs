using HousingApp.Application.Supply;

namespace HousingApp.Tests.Services;

public class LivingstonAlexanderSupplyRestrictionUnitTests
{
    [Theory]
    [InlineData("livingston-alexander", true)]
    [InlineData("Livingston-Alexander", true)]
    [InlineData("fesermayer", false)]
    [InlineData("dorn", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void IsRestrictedHouseCode_matches_stable_LA_catalog_code(string? code, bool expected)
    {
        Assert.Equal(expected, LivingstonAlexanderSupplyRestriction.IsRestrictedHouseCode(code));
    }

    [Theory]
    [InlineData("Livingston Alexander House", "livingston-alexander")]
    [InlineData("livingston alexander house", "livingston-alexander")]
    [InlineData("Howard L. Fesenmyer House", "fesermayer")]
    [InlineData("Dorn House", "dorn")]
    [InlineData("Unknown Hall", null)]
    [InlineData(null, null)]
    public void TryResolveHouseCodeFromResidenceHallName_maps_operational_halls_to_catalog_codes(
        string? hallName,
        string? expectedCode)
    {
        Assert.Equal(
            expectedCode,
            LivingstonAlexanderSupplyRestriction.TryResolveHouseCodeFromResidenceHallName(hallName));
    }

    [Fact]
    public void ToiletPaperItemId_matches_development_seed_stable_catalog_id()
    {
        Assert.Equal(
            Guid.Parse("55555555-5555-5555-5555-555555555501"),
            LivingstonAlexanderSupplyRestriction.ToiletPaperItemId);
    }

    [Fact]
    public void ResolveEffectiveHouseCode_prefers_trusted_assignment_over_self_report()
    {
        Assert.Equal(
            "fesermayer",
            LivingstonAlexanderSupplyRestriction.ResolveEffectiveHouseCode(
                trustedAssignmentHouseCode: "fesermayer",
                selfReportedHouseCode: "livingston-alexander"));

        Assert.Equal(
            "livingston-alexander",
            LivingstonAlexanderSupplyRestriction.ResolveEffectiveHouseCode(
                trustedAssignmentHouseCode: "livingston-alexander",
                selfReportedHouseCode: "fesermayer"));

        Assert.Equal(
            "livingston-alexander",
            LivingstonAlexanderSupplyRestriction.ResolveEffectiveHouseCode(
                trustedAssignmentHouseCode: null,
                selfReportedHouseCode: "livingston-alexander"));

        Assert.Null(
            LivingstonAlexanderSupplyRestriction.ResolveEffectiveHouseCode(
                trustedAssignmentHouseCode: null,
                selfReportedHouseCode: null));
    }

    [Fact]
    public void IsToiletPaperRestricted_for_effective_house_code()
    {
        Assert.True(LivingstonAlexanderSupplyRestriction.IsToiletPaperRestricted("livingston-alexander"));
        Assert.False(LivingstonAlexanderSupplyRestriction.IsToiletPaperRestricted("fesermayer"));
        Assert.False(LivingstonAlexanderSupplyRestriction.IsToiletPaperRestricted(null));
    }
}
