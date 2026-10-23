using System.Text.Json;
using HousingApp.Application.Services;
using HousingApp.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

// Separate process: no HTTP listener, development seed, owner bootstrap, or automatic migration.
try
{
    var allowed = new[] { "--house", "--hall-id", "--section-ids", "--apply" };
    var values = new Dictionary<string, string>(StringComparer.Ordinal);
    var apply = false;
    for (var i = 0; i < args.Length; i++)
    {
        if (!allowed.Contains(args[i])) throw new ArgumentException("Unknown argument.");
        if (args[i] == "--apply") { if (apply) throw new ArgumentException("Duplicate --apply."); apply = true; continue; }
        if (i + 1 >= args.Length || !values.TryAdd(args[i], args[++i])) throw new ArgumentException("Missing or duplicate argument.");
    }
    if (!values.TryGetValue("--house", out var house) ||
        !values.TryGetValue("--hall-id", out var hallText) || !Guid.TryParseExact(hallText, "D", out var hallId) ||
        !values.TryGetValue("--section-ids", out var sectionsText))
        throw new ArgumentException("Required: --house EXACT-CODE --hall-id UUID --section-ids UUID[,UUID]. Default is validation only; --apply writes.");
    var sectionIds = sectionsText.Split(',').Select(text => Guid.TryParseExact(text, "D", out var id)
        ? id : throw new ArgumentException("Section IDs must be canonical UUIDs; no inferred or repaired IDs.")).ToArray();
    var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
    if (string.IsNullOrWhiteSpace(connection)) throw new ArgumentException("Set ConnectionStrings__DefaultConnection through your operator secret environment. Do not pass it as an argument.");
    await using var db = new HousingDbContext(new DbContextOptionsBuilder<HousingDbContext>().UseNpgsql(connection).Options);
    if ((await db.Database.GetPendingMigrationsAsync()).Any())
        throw new ArgumentException("Pending migrations exist. Review and apply migrations through the normal release process first.");
    var result = await new CatalogMappingOperatorService(db, new HousingCatalogService()).ConfigureAsync(house, hallId, sectionIds, apply);
    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    // Read back the exact target after apply before reporting success.
    if (apply)
    {
        db.ChangeTracker.Clear();
        if (!await db.ResidenceHalls.AnyAsync(h => h.Id == hallId && h.CatalogHouseCode == house))
            throw new InvalidOperationException("Mapping readback failed.");
        Console.WriteLine("Mapping readback verified. No halls, sections, users, or assignments were created.");
    }
    return 0;
}
catch (ArgumentException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 2;
}
catch
{
    // Database exceptions can include private host/data values; do not print them.
    Console.Error.WriteLine("Mapping operation failed or conflicted; verify database state and operator configuration. No automatic retry.");
    return 1;
}
