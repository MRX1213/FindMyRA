using HousingApp.Application.Services;
using HousingApp.Domain.Entities;
using HousingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HousingApp.Tests.Integration;

public sealed class CatalogMappingOperatorTests
{
    [Fact]
    public async Task Mapping_requires_explicit_existing_ids_and_dry_run_does_not_write()
    {
        await using var db = new HousingDbContext(new DbContextOptionsBuilder<HousingDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var hallId = Guid.NewGuid();
        var sectionId = Guid.NewGuid();
        db.ResidenceHalls.Add(new ResidenceHall { Id = hallId, Name = "Operator verified hall", Campus = "Test", IsActive = true });
        db.SectionsSet.Add(new Section { Id = sectionId, ResidenceHallId = hallId, Name = "Verified section", Floor = 1, IsActive = true });
        await db.SaveChangesAsync();
        var service = new CatalogMappingOperatorService(db, new HousingCatalogService());
        await Assert.ThrowsAsync<ArgumentException>(() => service.ConfigureAsync("hemingway", hallId, [], apply: false));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ConfigureAsync("hemingway", hallId, [Guid.NewGuid()], apply: false));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ConfigureAsync("DORN", hallId, [sectionId], apply: false));
        var preview = await service.ConfigureAsync("hemingway", hallId, [sectionId], apply: false);
        Assert.Single(preview.Sections);
        Assert.Null((await db.ResidenceHalls.SingleAsync()).CatalogHouseCode);
        await service.ConfigureAsync("hemingway", hallId, [sectionId], apply: true);
        Assert.Equal("hemingway", (await db.ResidenceHalls.SingleAsync()).CatalogHouseCode);
        Assert.Equal(1, await db.ResidenceHalls.CountAsync());
        Assert.Equal(1, await db.SectionsSet.CountAsync());
    }
}
