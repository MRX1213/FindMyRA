using HousingApp.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Application.Services;

/// <summary>Operator-only, explicit mapping configuration. Never creates halls, sections, or assignments.</summary>
public sealed class CatalogMappingOperatorService(IApplicationDbContext db, HousingCatalogService catalog)
{
    public Task<CatalogMappingPreview> ConfigureAsync(string houseCode, Guid hallId,
        IReadOnlyList<Guid> sectionIds, bool apply, CancellationToken cancellationToken = default) =>
        db.ExecuteSerializableAsync(async () =>
        {
            if (!catalog.GetCatalog().Houses.Any(h => h.Code == houseCode))
                throw new ArgumentException("houseCode must be an exact catalog identifier.");
            if (hallId == Guid.Empty || sectionIds.Count == 0 || sectionIds.Any(id => id == Guid.Empty) || sectionIds.Distinct().Count() != sectionIds.Count)
                throw new ArgumentException("Explicit nonempty hall and section IDs are required; duplicate IDs are forbidden.");
            var hall = await db.ResidenceHalls.SingleOrDefaultAsync(h => h.Id == hallId && h.IsActive, cancellationToken)
                ?? throw new ArgumentException("The specified hall does not exist or is inactive.");
            if (hall.CatalogHouseCode is not null && hall.CatalogHouseCode != houseCode)
                throw new ArgumentException("Refusing to replace a different hall mapping. Review existing trusted data first.");
            if (await db.ResidenceHalls.AnyAsync(h => h.Id != hallId && h.CatalogHouseCode == houseCode, cancellationToken))
                throw new ArgumentException("This catalog house is already mapped to a different hall.");
            var sections = await db.Sections.AsNoTracking().Where(s => s.ResidenceHallId == hallId && s.IsActive).ToListAsync(cancellationToken);
            if (!sections.Select(s => s.Id).ToHashSet().SetEquals(sectionIds))
                throw new ArgumentException("Supply exactly all active section IDs for this hall. Mapping exposes every active section; omitted or foreign IDs are forbidden.");
            var house = catalog.GetCatalog().Houses.Single(h => h.Code == houseCode);
            if (!HousingCatalogService.IsFloorlessHouse(houseCode) &&
                house.Floors.Any(f => !sections.Any(s => s.Floor?.ToString(System.Globalization.CultureInfo.InvariantCulture) == f.Code)))
                throw new ArgumentException("Active sections do not cover every catalog floor. Configure verified sections first.");
            var preview = new CatalogMappingPreview(houseCode, hall.Id, hall.Name,
                sections.Select(s => new CatalogMappingSection(s.Id, s.Name, s.Floor)).OrderBy(s => s.Id).ToArray(), apply);
            if (apply)
            {
                hall.CatalogHouseCode = houseCode;
                await db.SaveChangesAsync(cancellationToken);
            }
            return preview;
        }, cancellationToken);
}

public sealed record CatalogMappingPreview(string HouseCode, Guid HallId, string HallName,
    IReadOnlyList<CatalogMappingSection> Sections, bool Applied);
public sealed record CatalogMappingSection(Guid Id, string Name, int? Floor);
