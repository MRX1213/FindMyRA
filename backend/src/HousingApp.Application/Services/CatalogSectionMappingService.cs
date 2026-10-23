using HousingApp.Application.Common.Interfaces;
using HousingApp.Application.DTOs.Users;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Application.Services;

public sealed class CatalogSectionMappingService(IApplicationDbContext dbContext)
{
    public const string Mapped = "Mapped";
    public const string Ambiguous = "Ambiguous";
    public const string Unconfigured = "Unconfigured";
    public const string Incomplete = "Incomplete";

    public async Task<CatalogSectionMappingResult> ResolveAsync(
        string? houseCode,
        string? floorCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(houseCode))
        {
            return new CatalogSectionMappingResult(Incomplete, [], null, null);
        }

        var normalizedHouse = houseCode.Trim().ToLowerInvariant();
        var hall = await dbContext.ResidenceHalls
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.IsActive && item.CatalogHouseCode == normalizedHouse,
                cancellationToken);

        if (hall is null)
        {
            return new CatalogSectionMappingResult(Unconfigured, [], null, null);
        }

        var sectionsQuery = dbContext.Sections
            .AsNoTracking()
            .Where(section =>
                section.ResidenceHallId == hall.Id &&
                section.IsActive);

        if (!HousingCatalogService.IsFloorlessHouse(normalizedHouse))
        {
            if (string.IsNullOrWhiteSpace(floorCode) || !int.TryParse(floorCode.Trim(), out var parsedFloor))
            {
                return new CatalogSectionMappingResult(Incomplete, [], hall.Id, hall.Name);
            }

            sectionsQuery = sectionsQuery.Where(section => section.Floor == parsedFloor);
        }
        // Floorless houses: prefer hall sections as configured (often a single null-floor section).
        // Never invent a North/South split from catalog alone.

        var candidates = await sectionsQuery
            .OrderBy(section => section.Floor)
            .ThenBy(section => section.Name)
            .Select(section => new StudentAccountPlacementOption(
                section.Id,
                section.Name,
                section.Floor,
                hall.Id,
                hall.Name,
                hall.Campus))
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return new CatalogSectionMappingResult(Unconfigured, [], hall.Id, hall.Name);
        }

        if (candidates.Count == 1)
        {
            return new CatalogSectionMappingResult(Mapped, candidates, hall.Id, hall.Name);
        }

        return new CatalogSectionMappingResult(Ambiguous, candidates, hall.Id, hall.Name);
    }
}

public sealed record CatalogSectionMappingResult(
    string Status,
    IReadOnlyList<StudentAccountPlacementOption> Candidates,
    Guid? ResidenceHallId,
    string? ResidenceHallName);
