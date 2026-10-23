using System.Text.Json;
using HousingApp.Application.Services;

namespace HousingApp.Tests.Services;

public class HousingCatalogServiceTests
{
    private readonly HousingCatalogService _sut = new();

    private static readonly string[] FloorlessCodes =
    [
        "baldwin", "cather", "faulkner", "fitz", "hemingway", "elliot", "melville", "stein"
    ];

    private static readonly Dictionary<string, int> ExpectedPlacementCounts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["baldwin"] = 58,
        ["faulkner"] = 62,
        ["reed-coit"] = 99,
        ["rice"] = 109,
        ["cather"] = 46,
        ["fitz"] = 46,
        ["stein"] = 36,
        ["melville"] = 36,
        ["hemingway"] = 36,
        ["elliot"] = 36,
        ["livingston-alexander"] = 176,
        ["fesermayer"] = 144,
        ["dorn"] = 93
    };

    [Fact]
    public void GetCatalog_returns_exact_campus_inventory_with_thirteen_buildings_and_source_bijection()
    {
        var catalog = _sut.GetCatalog();
        Assert.True(catalog.IsAvailable);
        Assert.Equal(13, catalog.Houses.Count);
        Assert.Equal(977, ExpectedPlacementCounts.Values.Sum());

        var source = LoadSanitizedSource();
        var sourceIds = source.Buildings
            .SelectMany(b => b.Placements)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(977, sourceIds.Length);
        Assert.Equal(977, sourceIds.Distinct(StringComparer.Ordinal).Count());

        var catalogIds = HousingCatalogService.EnumerateSourceIdentifiers(catalog.Houses)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(sourceIds, catalogIds);

        foreach (var building in source.Buildings)
        {
            var houseCode = building.Prefix switch
            {
                "FE" => "fesermayer",
                "LA" => "livingston-alexander",
                "DN" => "dorn",
                "BA" => "baldwin",
                "FA" => "faulkner",
                "RC" => "reed-coit",
                "RI" => "rice",
                "CA" => "cather",
                "FI" => "fitz",
                "ST" => "stein",
                "ME" => "melville",
                "HE" => "hemingway",
                "EL" => "elliot",
                _ => throw new InvalidOperationException(building.Prefix)
            };
            var house = Assert.Single(catalog.Houses, h => h.Code == houseCode);
            Assert.Equal(building.Name, house.Name);
            Assert.Equal(building.ClassStanding, house.ClassStanding);
            Assert.Equal(ExpectedPlacementCounts[houseCode], building.Placements.Count);
        }

        Assert.DoesNotContain(
            HousingCatalogService.EnumerateSourceIdentifiers(catalog.Houses),
            id => id.Contains("unspecified", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GetCatalog_floorless_houses_expose_rooms_directly_without_floor_sentinel()
    {
        var catalog = _sut.GetCatalog();
        foreach (var code in FloorlessCodes)
        {
            var house = Assert.Single(catalog.Houses, h => h.Code == code);
            Assert.Empty(house.Floors);
            Assert.NotEmpty(house.Rooms);
            Assert.True(HousingCatalogService.IsFloorlessHouse(code));
            Assert.DoesNotContain(house.Rooms, r =>
                r.Code.Equals("unspecified", StringComparison.OrdinalIgnoreCase) ||
                r.Name.Contains("Floor not specified", StringComparison.OrdinalIgnoreCase));
            Assert.All(house.Rooms, r => Assert.StartsWith("Unit ", r.Name, StringComparison.Ordinal));
        }

        var baldwin = Assert.Single(catalog.Houses, h => h.Code == "baldwin");
        var unit01 = Assert.Single(baldwin.Rooms, r => r.Code == "01");
        Assert.Equal("Unit 01", unit01.Name);
        Assert.Contains(unit01.BedLocations, b => b.Code == "3A" && b.Name == "BA-01-3A");

        var cather = Assert.Single(catalog.Houses, h => h.Code == "cather");
        Assert.Empty(cather.Floors);
        Assert.Equal(ExpectedPlacementCounts["cather"], cather.Rooms.Sum(r => r.BedLocations.Count));
    }

    [Fact]
    public void GetCatalog_floored_houses_keep_actual_floors_for_FE_LA_DN_RC_RI()
    {
        foreach (var code in new[] { "fesermayer", "livingston-alexander", "dorn", "reed-coit", "rice" })
        {
            var house = Assert.Single(_sut.GetCatalog().Houses, h => h.Code == code);
            Assert.Empty(house.Rooms);
            Assert.Equal(new[] { "1", "2", "3" }, house.Floors.Select(f => f.Code).ToArray());
            Assert.False(HousingCatalogService.IsFloorlessHouse(code));
        }
    }

    [Fact]
    public void GetCatalog_returns_exact_Fesermayer_inventory_matching_verified_fixture()
    {
        var expected = LoadFezermayerFixture();
        var freshman = Assert.Single(_sut.GetCatalog().Houses, h => h.Code == "fesermayer");

        Assert.Equal("Fesermayer", freshman.Name);
        Assert.Equal("Freshman", freshman.ClassStanding);
        Assert.Empty(freshman.Rooms);

        var expectedFloors = expected.GetProperty("floors");
        Assert.Equal(3, freshman.Floors.Count);
        Assert.Equal(new[] { "1", "2", "3" }, freshman.Floors.Select(f => f.Code).ToArray());

        var totalRooms = 0;
        var totalSpaces = 0;

        foreach (var floorProperty in expectedFloors.EnumerateObject())
        {
            var floor = Assert.Single(freshman.Floors, f => f.Code == floorProperty.Name);
            Assert.Equal($"Floor {floorProperty.Name}", floor.Name);

            var expectedRooms = floorProperty.Value.EnumerateObject().ToArray();
            Assert.Equal(expectedRooms.Length, floor.Rooms.Count);
            Assert.Equal(
                expectedRooms.Select(r => r.Name).ToArray(),
                floor.Rooms.Select(r => r.Code).ToArray());

            foreach (var roomProperty in expectedRooms)
            {
                var room = Assert.Single(floor.Rooms, r => r.Code == roomProperty.Name);
                Assert.Equal(roomProperty.Name, room.Name);
                var expectedSpaces = roomProperty.Value.EnumerateArray()
                    .Select(s => s.GetString()!)
                    .ToArray();
                Assert.Equal(expectedSpaces, room.BedLocations.Select(b => b.Code).ToArray());
                foreach (var space in expectedSpaces)
                {
                    Assert.Equal(
                        $"FE-{room.Code}{space}",
                        room.BedLocations.Single(b => b.Code == space).Name);
                }

                totalRooms++;
                totalSpaces += expectedSpaces.Length;
            }
        }

        Assert.Equal(expected.GetProperty("roomCount").GetInt32(), totalRooms);
        Assert.Equal(expected.GetProperty("spaceCount").GetInt32(), totalSpaces);
        Assert.Equal(36, totalRooms);
        Assert.Equal(144, totalSpaces);

        var provenance = expected.GetProperty("provenance");
        Assert.Equal(10, provenance.GetProperty("screenshotIds").GetArrayLength());
        Assert.Equal(124, provenance.GetProperty("priorScreenshotSpaceCount").GetInt32());
        Assert.Equal(144, provenance.GetProperty("correctedSpaceCount").GetInt32());
        Assert.Equal(
            "campus-placements-sanitized.json",
            provenance.GetProperty("correctionSource").GetString());
        Assert.Contains(
            "Fesermayer",
            provenance.GetProperty("spelling").GetString());
    }

    [Fact]
    public void GetCatalog_Fesermayer_309_and_310_match_workbook_slots()
    {
        var freshman = Assert.Single(_sut.GetCatalog().Houses, h => h.Code == "fesermayer");
        var floor3 = Assert.Single(freshman.Floors, f => f.Code == "3");

        var room309 = Assert.Single(floor3.Rooms, r => r.Code == "309");
        Assert.Equal(
            new[] { "C-A", "C-B", "D-A", "D-B" },
            room309.BedLocations.Select(b => b.Code).ToArray());
        Assert.DoesNotContain(room309.BedLocations, b => b.Code == "D");

        var room310 = Assert.Single(floor3.Rooms, r => r.Code == "310");
        Assert.Equal(
            new[] { "C-A", "C-B", "D-A", "H-A", "H-B" },
            room310.BedLocations.Select(b => b.Code).ToArray());
        Assert.Contains(room310.BedLocations, b => b.Code == "D-A");
    }

    [Fact]
    public void GetCatalog_returns_exact_Dorn_inventory_matching_verified_fixture()
    {
        var expected = LoadDornFixture();
        var dorn = Assert.Single(_sut.GetCatalog().Houses, h => h.Code == "dorn");

        Assert.Equal("Dorn", dorn.Name);
        Assert.Equal("Upperclassman", dorn.ClassStanding);
        Assert.Empty(dorn.Rooms);

        var expectedFloors = expected.GetProperty("floors");
        Assert.Equal(3, dorn.Floors.Count);

        var totalRooms = 0;
        var totalSpaces = 0;

        foreach (var floorProperty in expectedFloors.EnumerateObject())
        {
            var floor = Assert.Single(dorn.Floors, f => f.Code == floorProperty.Name);
            var expectedRooms = floorProperty.Value.EnumerateObject().ToArray();
            Assert.Equal(expectedRooms.Length, floor.Rooms.Count);

            foreach (var roomProperty in expectedRooms)
            {
                var room = Assert.Single(floor.Rooms, r => r.Code == roomProperty.Name);
                var expectedSpaces = roomProperty.Value.EnumerateArray()
                    .Select(s => s.GetString()!)
                    .ToArray();
                Assert.Equal(expectedSpaces, room.BedLocations.Select(b => b.Code).ToArray());
                foreach (var space in expectedSpaces)
                {
                    Assert.Equal(
                        $"DN-{room.Code}{space}",
                        room.BedLocations.Single(b => b.Code == space).Name);
                }

                totalRooms++;
                totalSpaces += expectedSpaces.Length;
            }
        }

        Assert.Equal(expected.GetProperty("roomCount").GetInt32(), totalRooms);
        Assert.Equal(expected.GetProperty("spaceCount").GetInt32(), totalSpaces);
        Assert.Equal(25, totalRooms);
        Assert.Equal(93, totalSpaces);
    }

    [Fact]
    public void GetCatalog_Dorn_room_108_omits_invented_C_B_and_309_uses_D_A_not_placeholder_D()
    {
        var dorn = Assert.Single(_sut.GetCatalog().Houses, h => h.Code == "dorn");
        var floor1 = Assert.Single(dorn.Floors, f => f.Code == "1");
        var room108 = Assert.Single(floor1.Rooms, r => r.Code == "108");
        Assert.Equal(new[] { "C-A", "D-A", "D-B" }, room108.BedLocations.Select(b => b.Code).ToArray());
        Assert.DoesNotContain(room108.BedLocations, b => b.Code == "C-B");

        var floor3 = Assert.Single(dorn.Floors, f => f.Code == "3");
        var room309 = Assert.Single(floor3.Rooms, r => r.Code == "309");
        Assert.Contains(room309.BedLocations, b => b.Code == "D-A");
        Assert.DoesNotContain(room309.BedLocations, b => b.Code == "D");
    }

    [Fact]
    public void GetCatalog_returns_exact_LivingstonAlexander_inventory_matching_verified_fixture()
    {
        var expected = LoadLivingstonAlexanderFixture();
        var la = Assert.Single(_sut.GetCatalog().Houses, h => h.Code == "livingston-alexander");

        Assert.Equal("Livingston Alexander", la.Name);
        Assert.Equal("Freshman", la.ClassStanding);
        Assert.Empty(la.Rooms);

        var expectedFloors = expected.GetProperty("floors");
        Assert.Equal(3, la.Floors.Count);

        var totalRooms = 0;
        var totalSpaces = 0;

        foreach (var floorProperty in expectedFloors.EnumerateObject())
        {
            var floor = Assert.Single(la.Floors, f => f.Code == floorProperty.Name);
            var expectedRooms = floorProperty.Value.EnumerateObject().ToArray();
            Assert.Equal(expectedRooms.Length, floor.Rooms.Count);

            foreach (var roomProperty in expectedRooms)
            {
                var room = Assert.Single(floor.Rooms, r => r.Code == roomProperty.Name);
                var expectedSpaces = roomProperty.Value.EnumerateArray()
                    .Select(s => s.GetString()!)
                    .ToArray();
                Assert.Equal(expectedSpaces, room.BedLocations.Select(b => b.Code).ToArray());
                foreach (var space in expectedSpaces)
                {
                    Assert.Equal(
                        $"LA{room.Code}{space}",
                        room.BedLocations.Single(b => b.Code == space).Name);
                }

                totalRooms++;
                totalSpaces += expectedSpaces.Length;
            }
        }

        Assert.Equal(expected.GetProperty("roomCount").GetInt32(), totalRooms);
        Assert.Equal(expected.GetProperty("spaceCount").GetInt32(), totalSpaces);
        Assert.Equal(91, totalRooms);
        Assert.Equal(176, totalSpaces);

        var floor1 = Assert.Single(la.Floors, f => f.Code == "1");
        Assert.DoesNotContain(floor1.Rooms, r => r.Code is "150" or "151" or "152");

        var provenance = expected.GetProperty("provenance");
        Assert.Contains("LA-154-A", provenance.GetProperty("identifierAdditions").EnumerateArray().Select(x => x.GetString()));
        Assert.Contains("LA-114-B", provenance.GetProperty("identifierRemovals").EnumerateArray().Select(x => x.GetString()));
    }

    [Fact]
    public void GetCatalog_LivingstonAlexander_uses_workbook_slots_and_LA_labels()
    {
        var la = Assert.Single(_sut.GetCatalog().Houses, h => h.Code == "livingston-alexander");
        var floor1 = Assert.Single(la.Floors, f => f.Code == "1");

        var room121 = Assert.Single(floor1.Rooms, r => r.Code == "121");
        Assert.Equal(new[] { "A", "B" }, room121.BedLocations.Select(b => b.Code).ToArray());
        Assert.Equal("LA121A", room121.BedLocations.Single(b => b.Code == "A").Name);

        var room114 = Assert.Single(floor1.Rooms, r => r.Code == "114");
        Assert.Equal(new[] { "A" }, room114.BedLocations.Select(b => b.Code).ToArray());
        Assert.DoesNotContain(room114.BedLocations, b => b.Code == "B");

        var room154 = Assert.Single(floor1.Rooms, r => r.Code == "154");
        Assert.Equal(new[] { "A", "B" }, room154.BedLocations.Select(b => b.Code).ToArray());

        var fez = Assert.Single(_sut.GetCatalog().Houses, h => h.Code == "fesermayer");
        var fez101 = Assert.Single(Assert.Single(fez.Floors, f => f.Code == "1").Rooms, r => r.Code == "101");
        Assert.Equal("FE-101H-A", fez101.BedLocations.Single(b => b.Code == "H-A").Name);
    }

    [Theory]
    [InlineData("Freshman", "fesermayer", "1", "101", "H-A")]
    [InlineData("Freshman", "fesermayer", "1", "102", "D-B")]
    [InlineData("Freshman", "fesermayer", "2", "201", "H-B")]
    [InlineData("Freshman", "fesermayer", "2", "203", "D-A")]
    [InlineData("Freshman", "fesermayer", "3", "309", "C-A")]
    [InlineData("Freshman", "fesermayer", "3", "309", "D-A")]
    [InlineData("Freshman", "fesermayer", "3", "310", "D-A")]
    [InlineData("Freshman", "fesermayer", "3", "312", "C-A")]
    [InlineData("Freshman", "livingston-alexander", "1", "121", "A")]
    [InlineData("Freshman", "livingston-alexander", "1", "114", "A")]
    [InlineData("Freshman", "livingston-alexander", "1", "154", "A")]
    [InlineData("Freshman", "livingston-alexander", "1", "154", "B")]
    [InlineData("Freshman", "livingston-alexander", "3", "351", "B")]
    [InlineData("Upperclassman", "dorn", "1", "108", "C-A")]
    [InlineData("Upperclassman", "dorn", "3", "309", "D-A")]
    [InlineData("Upperclassman", "reed-coit", "1", "108", "C-A")]
    [InlineData("Upperclassman", "rice", "1", "105", "C-A")]
    public void TryValidateSelection_accepts_valid_floored_combinations(
        string classStanding,
        string houseCode,
        string floorCode,
        string roomCode,
        string bedLocationCode)
    {
        var ok = _sut.TryValidateSelection(
            classStanding,
            houseCode,
            floorCode,
            roomCode,
            bedLocationCode,
            out var errorCode,
            out var errorMessage);

        Assert.True(ok);
        Assert.Null(errorCode);
        Assert.Null(errorMessage);
    }

    [Theory]
    [InlineData("Upperclassman", "baldwin", "01", "3A")]
    [InlineData("Upperclassman", "cather", "01", "2A")]
    [InlineData("Upperclassman", "faulkner", "01", "2A")]
    [InlineData("Upperclassman", "fitz", "01", "2A")]
    [InlineData("Upperclassman", "hemingway", "01", "2A")]
    [InlineData("Upperclassman", "elliot", "01", "2A")]
    [InlineData("Upperclassman", "melville", "01", "2A")]
    [InlineData("Upperclassman", "stein", "01", "2A")]
    public void TryValidateSelection_accepts_valid_floorless_combinations_with_null_floor(
        string classStanding,
        string houseCode,
        string roomCode,
        string bedLocationCode)
    {
        var ok = _sut.TryValidateSelection(
            classStanding,
            houseCode,
            null,
            roomCode,
            bedLocationCode,
            out var errorCode,
            out var errorMessage);

        Assert.True(ok, $"Expected valid floorless selection for {houseCode}: {errorCode}");
        Assert.Null(errorCode);
        Assert.Null(errorMessage);
    }

    [Theory]
    [InlineData("Freshman", "dorn", "3", "309", "C-A")]
    [InlineData("Upperclassman", "fesermayer", "3", "307", "D-A")]
    [InlineData("Upperclassman", "livingston-alexander", "1", "121", "A")]
    [InlineData("Freshman", "fesermayer", null, "309", "C-A")]
    [InlineData("Freshman", "fesermayer", "", "309", "C-A")]
    [InlineData("Freshman", "fesermayer", "2", "309", "C-A")]
    [InlineData("Freshman", "fesermayer", "4", "309", "C-A")]
    [InlineData("Freshman", "fesermayer", "3", "399", "C-A")]
    [InlineData("Freshman", "fesermayer", "3", "309", "D")]
    [InlineData("Freshman", "fesermayer", "3", "309", "H-A")]
    [InlineData("Freshman", "north-hall", "3", "309", "C-A")]
    [InlineData("Freshman", "livingston-alexander", "2", "121", "A")]
    [InlineData("Freshman", "livingston-alexander", "1", "150", "A")]
    [InlineData("Freshman", "livingston-alexander", "1", "114", "B")]
    [InlineData("Freshman", "livingston-alexander", "1", "153", "B")]
    [InlineData("Freshman", "livingston-alexander", "1", "121", "C-A")]
    [InlineData("Upperclassman", "dorn", "1", "209", "C-A")]
    [InlineData("Upperclassman", "dorn", "1", "108", "C-B")]
    [InlineData("Upperclassman", "dorn", "3", "309", "D")]
    [InlineData("Upperclassman", "dorn", "3", "315", "C-A")]
    public void TryValidateSelection_rejects_invalid_floored_combinations(
        string classStanding,
        string houseCode,
        string? floorCode,
        string roomCode,
        string bedLocationCode)
    {
        var ok = _sut.TryValidateSelection(
            classStanding,
            houseCode,
            floorCode,
            roomCode,
            bedLocationCode,
            out var errorCode,
            out _);

        Assert.False(ok);
        Assert.Equal("HOUSING_SELECTION_INVALID", errorCode);
    }

    [Theory]
    [InlineData("Upperclassman", "baldwin", "1", "01", "3A")]
    [InlineData("Upperclassman", "baldwin", "unspecified", "01", "3A")]
    [InlineData("Upperclassman", "cather", "2", "01", "2A")]
    [InlineData("Upperclassman", "faulkner", "Floor not specified", "01", "2A")]
    [InlineData("Freshman", "baldwin", null, "01", "3A")]
    [InlineData("Upperclassman", "baldwin", null, "99", "3A")]
    [InlineData("Upperclassman", "baldwin", null, "01", "9Z")]
    public void TryValidateSelection_rejects_invalid_floorless_combinations(
        string classStanding,
        string houseCode,
        string? floorCode,
        string roomCode,
        string bedLocationCode)
    {
        var ok = _sut.TryValidateSelection(
            classStanding,
            houseCode,
            floorCode,
            roomCode,
            bedLocationCode,
            out var errorCode,
            out _);

        Assert.False(ok);
        Assert.Equal("HOUSING_SELECTION_INVALID", errorCode);
    }

    [Fact]
    public void TryValidateSelection_requires_explicit_floor_for_floored_houses()
    {
        var ok = _sut.TryValidateSelection(
            "Freshman",
            "fesermayer",
            null,
            "309",
            "C-A",
            out var errorCode,
            out _);

        Assert.False(ok);
        Assert.Equal("HOUSING_SELECTION_INVALID", errorCode);
    }

    [Fact]
    public void TryValidateSelection_allows_empty_optional_housing()
    {
        var ok = _sut.TryValidateSelection(
            "Freshman",
            null,
            null,
            null,
            null,
            out var errorCode,
            out _);

        Assert.True(ok);
        Assert.Null(errorCode);
    }

    [Fact]
    public void HousesFor_filters_by_class_standing_with_exactly_two_freshman_buildings()
    {
        var freshmanHouses = _sut.HousesFor("Freshman");
        Assert.Equal(2, freshmanHouses.Count);
        Assert.Equal(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "fesermayer", "livingston-alexander" },
            freshmanHouses.Select(h => h.Code).ToHashSet(StringComparer.OrdinalIgnoreCase));
        Assert.Equal(
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Fesermayer", "Livingston Alexander" },
            freshmanHouses.Select(h => h.Name).ToHashSet(StringComparer.OrdinalIgnoreCase));
        Assert.All(freshmanHouses, h =>
        {
            Assert.Equal("Freshman", h.ClassStanding);
            Assert.Equal(3, h.Floors.Count);
            Assert.Empty(h.Rooms);
        });

        var upperHouses = _sut.HousesFor("Upperclassman");
        Assert.Equal(11, upperHouses.Count);
        Assert.Contains(upperHouses, h => h.Code == "dorn");
        Assert.All(FloorlessCodes, code => Assert.Contains(upperHouses, h => h.Code == code));
        Assert.DoesNotContain(upperHouses, h => h.Code is "fesermayer" or "livingston-alexander");
        Assert.All(upperHouses.Where(h => FloorlessCodes.Contains(h.Code)), h =>
        {
            Assert.Empty(h.Floors);
            Assert.NotEmpty(h.Rooms);
        });
    }

    [Fact]
    public void Catalog_contains_only_allowlisted_identifiers_and_legend_no_personal_data_keys()
    {
        var source = LoadSanitizedSource();
        Assert.Contains("Only allowlisted", source.Privacy, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("resident", source.Privacy, StringComparison.OrdinalIgnoreCase);

        var json = File.ReadAllText(SanitizedFixturePath());
        Assert.DoesNotContain("\"firstName\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"lastName\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"email\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"ssn\"", json, StringComparison.OrdinalIgnoreCase);

        foreach (var building in source.Buildings)
        {
            Assert.All(building.Placements, id =>
                Assert.StartsWith(building.Prefix + "-", id, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static string SanitizedFixturePath() =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "campus-placements-sanitized.json");

    private static SanitizedSource LoadSanitizedSource()
    {
        var path = SanitizedFixturePath();
        Assert.True(File.Exists(path), $"Missing sanitized fixture at {path}");
        return JsonSerializer.Deserialize<SanitizedSource>(
            File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    private static JsonElement LoadDornFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "dorn-catalog-verified.json");
        Assert.True(File.Exists(path), $"Missing Dorn fixture at {path}");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.Clone();
    }

    private static JsonElement LoadFezermayerFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "fezermayer-catalog-verified.json");
        Assert.True(File.Exists(path), $"Missing Fesermayer fixture at {path}");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.Clone();
    }

    private static JsonElement LoadLivingstonAlexanderFixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "livingston-alexander-catalog-verified.json");
        Assert.True(File.Exists(path), $"Missing Livingston Alexander fixture at {path}");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.Clone();
    }

    private sealed class SanitizedSource
    {
        public string Privacy { get; init; } = "";
        public List<SanitizedBuilding> Buildings { get; init; } = [];
    }

    private sealed class SanitizedBuilding
    {
        public string Prefix { get; init; } = "";
        public string Name { get; init; } = "";
        public string ClassStanding { get; init; } = "";
        public List<string> Placements { get; init; } = [];
    }
}
