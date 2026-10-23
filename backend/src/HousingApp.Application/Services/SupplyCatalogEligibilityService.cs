using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.Supply;
using HousingApp.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Application.Services;

public interface ISupplyCatalogEligibilityService
{
    /// <summary>
    /// Supply item ids omitted from the student-facing catalog and rejected on create.
    /// Non-students receive an empty set (staff still see historical orders via request APIs).
    /// </summary>
    Task<IReadOnlySet<Guid>> GetRestrictedSupplyItemIdsAsync(
        Guid userId,
        UserRole role,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Resolves LA toilet-paper restrictions from trusted assignment first, then self-report only.
/// Never trusts client-supplied building input.
/// </summary>
public sealed class SupplyCatalogEligibilityService : ISupplyCatalogEligibilityService
{
    private readonly IApplicationDbContext _dbContext;

    public SupplyCatalogEligibilityService(IApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlySet<Guid>> GetRestrictedSupplyItemIdsAsync(
        Guid userId,
        UserRole role,
        CancellationToken cancellationToken = default)
    {
        if (role != UserRole.Student)
        {
            return new HashSet<Guid>();
        }

        var effectiveHouseCode = await ResolveEffectiveHouseCodeAsync(userId, cancellationToken);
        return LivingstonAlexanderSupplyRestriction.RestrictedSupplyItemIdsForHouse(effectiveHouseCode);
    }

    private async Task<string?> ResolveEffectiveHouseCodeAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        // Non-null hall name means an active trusted assignment exists; never fall back to
        // self-report in that case (trusted assignment wins even if the hall is unmapped).
        var trustedHallName = await _dbContext.HousingAssignments
            .AsNoTracking()
            .Where(assignment =>
                assignment.UserId == userId &&
                assignment.Status == AssignmentStatus.Active &&
                assignment.StartsAt <= now &&
                (assignment.EndsAt == null || assignment.EndsAt > now))
            .OrderByDescending(assignment => assignment.StartsAt)
            .Join(
                _dbContext.Sections.AsNoTracking(),
                assignment => assignment.SectionId,
                section => section.Id,
                (assignment, section) => section.ResidenceHallId)
            .Join(
                _dbContext.ResidenceHalls.AsNoTracking(),
                hallId => hallId,
                hall => hall.Id,
                (_, hall) => hall.Name)
            .FirstOrDefaultAsync(cancellationToken);

        if (trustedHallName is not null)
        {
            return LivingstonAlexanderSupplyRestriction.TryResolveHouseCodeFromResidenceHallName(
                trustedHallName);
        }

        var selfReportedHouseCode = await _dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.SelfReportedHouseCode)
            .FirstOrDefaultAsync(cancellationToken);

        return LivingstonAlexanderSupplyRestriction.ResolveEffectiveHouseCode(
            trustedAssignmentHouseCode: null,
            selfReportedHouseCode: selfReportedHouseCode);
    }
}
