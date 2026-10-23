using System.Text.Json;
using HousingApp.Application.DTOs.Housing;

namespace HousingApp.Application.Services;

/// <summary>
/// Student-facing housing catalog for self-reported onboarding selection.
/// Built from the allowlisted sanitized placement artifact only (identifiers + legend).
/// Self-reported choices remain unverified and never create trusted assignments.
/// </summary>
public sealed class HousingCatalogService
{
    public const string AvailableStatus = "Available";
    public const string AvailableMessage =
        "Select your residence, room, and space (and floor when the building uses floors). Self-reported housing is unverified and does not grant trusted RA coverage.";

    /// <summary>
    /// Unit-style buildings with no workbook floor labels. Catalog exposes rooms on the
    /// house directly (empty Floors); callers must omit floor codes.
    /// </summary>
    public static readonly IReadOnlySet<string> FloorlessHouseCodes =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "baldwin",
            "cather",
            "faulkner",
            "fitz",
            "hemingway",
            "elliot",
            "melville",
            "stein"
        };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly IReadOnlyDictionary<string, string> HouseCodesByPrefix =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["FE"] = "fesermayer",
            ["LA"] = "livingston-alexander",
            ["DN"] = "dorn",
            ["BA"] = "baldwin",
            ["FA"] = "faulkner",
            ["RC"] = "reed-coit",
            ["RI"] = "rice",
            ["CA"] = "cather",
            ["FI"] = "fitz",
            ["ST"] = "stein",
            ["ME"] = "melville",
            ["HE"] = "hemingway",
            ["EL"] = "elliot"
        };

    private static readonly HashSet<string> SuitePrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "FE", "DN", "RC", "RI"
    };

    private static readonly HashSet<string> UnitPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "BA", "FA", "CA", "FI", "EL", "HE", "ME", "ST"
    };

    private static readonly IReadOnlyList<HousingCatalogHouseDto> CatalogHouses = BuildHouses();

    public HousingCatalogResponse GetCatalog() =>
        new(
            IsAvailable: true,
            Status: AvailableStatus,
            Message: AvailableMessage,
            Houses: CatalogHouses);

    public IReadOnlyList<HousingCatalogHouseDto> HousesFor(string? classStanding)
    {
        if (string.IsNullOrWhiteSpace(classStanding))
        {
            return Array.Empty<HousingCatalogHouseDto>();
        }

        return CatalogHouses
            .Where(house => string.Equals(house.ClassStanding, classStanding.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    public static bool IsFloorlessHouse(string? houseCode) =>
        !string.IsNullOrWhiteSpace(houseCode) && FloorlessHouseCodes.Contains(houseCode.Trim());

    public bool TryValidateSelection(
        string? classStanding,
        string? houseCode,
        string? floorCode,
        string? roomCode,
        string? bedLocationCode,
        out string? errorCode,
        out string? errorMessage)
    {
        var hasAny =
            !string.IsNullOrWhiteSpace(houseCode) ||
            !string.IsNullOrWhiteSpace(floorCode) ||
            !string.IsNullOrWhiteSpace(roomCode) ||
            !string.IsNullOrWhiteSpace(bedLocationCode);

        if (!hasAny)
        {
            errorCode = null;
            errorMessage = null;
            return true;
        }

        if (string.IsNullOrWhiteSpace(classStanding) ||
            string.IsNullOrWhiteSpace(houseCode) ||
            string.IsNullOrWhiteSpace(roomCode) ||
            string.IsNullOrWhiteSpace(bedLocationCode))
        {
            return Invalid(out errorCode, out errorMessage);
        }

        var house = HousesFor(classStanding)
            .FirstOrDefault(item => string.Equals(item.Code, houseCode.Trim(), StringComparison.OrdinalIgnoreCase));
        if (house is null)
        {
            return Invalid(out errorCode, out errorMessage);
        }

        var floorless = house.Floors.Count == 0;
        if (floorless)
        {
            if (!string.IsNullOrWhiteSpace(floorCode))
            {
                return Invalid(out errorCode, out errorMessage);
            }

            var unitRoom = house.Rooms.FirstOrDefault(item =>
                string.Equals(item.Code, roomCode.Trim(), StringComparison.OrdinalIgnoreCase));
            if (unitRoom is null)
            {
                return Invalid(out errorCode, out errorMessage);
            }

            var unitBed = unitRoom.BedLocations.FirstOrDefault(item =>
                string.Equals(item.Code, bedLocationCode.Trim(), StringComparison.OrdinalIgnoreCase));
            if (unitBed is null)
            {
                return Invalid(out errorCode, out errorMessage);
            }

            errorCode = null;
            errorMessage = null;
            return true;
        }

        if (string.IsNullOrWhiteSpace(floorCode))
        {
            return Invalid(out errorCode, out errorMessage);
        }

        var floor = house.Floors.FirstOrDefault(item =>
            string.Equals(item.Code, floorCode.Trim(), StringComparison.OrdinalIgnoreCase));
        if (floor is null)
        {
            return Invalid(out errorCode, out errorMessage);
        }

        var room = floor.Rooms.FirstOrDefault(item =>
            string.Equals(item.Code, roomCode.Trim(), StringComparison.OrdinalIgnoreCase));
        if (room is null)
        {
            return Invalid(out errorCode, out errorMessage);
        }

        var bed = room.BedLocations.FirstOrDefault(item =>
            string.Equals(item.Code, bedLocationCode.Trim(), StringComparison.OrdinalIgnoreCase));
        if (bed is null)
        {
            return Invalid(out errorCode, out errorMessage);
        }

        errorCode = null;
        errorMessage = null;
        return true;
    }

    /// <summary>
    /// Reconstructs full sanitized source identifiers for audit/bijection checks.
    /// </summary>
    public static IReadOnlyList<string> EnumerateSourceIdentifiers(IEnumerable<HousingCatalogHouseDto> houses)
    {
        var results = new List<string>();
        foreach (var house in houses)
        {
            var prefix = HouseCodesByPrefix.First(pair =>
                string.Equals(pair.Value, house.Code, StringComparison.OrdinalIgnoreCase)).Key;

            if (house.Floors.Count == 0)
            {
                foreach (var room in house.Rooms)
                {
                    foreach (var bed in room.BedLocations)
                    {
                        results.Add(ToSourceIdentifier(prefix, room.Code, bed.Code));
                    }
                }

                continue;
            }

            foreach (var floor in house.Floors)
            {
                foreach (var room in floor.Rooms)
                {
                    foreach (var bed in room.BedLocations)
                    {
                        results.Add(ToSourceIdentifier(prefix, room.Code, bed.Code));
                    }
                }
            }
        }

        return results;
    }

    public static string ToSourceIdentifier(string prefix, string roomCode, string bedLocationCode)
    {
        prefix = prefix.Trim().ToUpperInvariant();
        if (string.Equals(prefix, "LA", StringComparison.Ordinal))
        {
            return $"LA-{roomCode}-{bedLocationCode}";
        }

        if (UnitPrefixes.Contains(prefix))
        {
            return $"{prefix}-{roomCode}-{bedLocationCode}";
        }

        return $"{prefix}-{roomCode}{bedLocationCode}";
    }

    private static bool Invalid(out string? errorCode, out string? errorMessage)
    {
        errorCode = "HOUSING_SELECTION_INVALID";
        errorMessage = "The selected housing location is not in the published catalog.";
        return false;
    }

    private static IReadOnlyList<HousingCatalogHouseDto> BuildHouses()
    {
        var document = LoadSanitizedDocument();
        var houses = new List<HousingCatalogHouseDto>(document.Buildings.Count);

        foreach (var building in document.Buildings)
        {
            if (!HouseCodesByPrefix.TryGetValue(building.Prefix, out var houseCode))
            {
                throw new InvalidOperationException($"Unknown building prefix '{building.Prefix}'.");
            }

            var prefix = building.Prefix.Trim().ToUpperInvariant();
            if (UnitPrefixes.Contains(prefix))
            {
                houses.Add(new HousingCatalogHouseDto(
                    Code: houseCode,
                    Name: building.Name,
                    ClassStanding: building.ClassStanding,
                    Floors: Array.Empty<HousingCatalogFloorDto>(),
                    Rooms: ParseUnitRooms(prefix, building.Placements)));
            }
            else
            {
                houses.Add(new HousingCatalogHouseDto(
                    Code: houseCode,
                    Name: building.Name,
                    ClassStanding: building.ClassStanding,
                    Floors: BuildFloors(building),
                    Rooms: Array.Empty<HousingCatalogRoomDto>()));
            }
        }

        return houses;
    }

    private static IReadOnlyList<HousingCatalogFloorDto> BuildFloors(SanitizedBuilding building)
    {
        var prefix = building.Prefix.Trim().ToUpperInvariant();
        var roomsByFloor = new SortedDictionary<string, SortedDictionary<string, List<ParsedSpace>>>(
            StringComparer.Ordinal);

        foreach (var placement in building.Placements)
        {
            var parsed = ParsePlacement(prefix, placement);
            if (!roomsByFloor.TryGetValue(parsed.FloorCode, out var rooms))
            {
                rooms = new SortedDictionary<string, List<ParsedSpace>>(RoomCodeComparer.Instance);
                roomsByFloor[parsed.FloorCode] = rooms;
            }

            if (!rooms.TryGetValue(parsed.RoomCode, out var spaces))
            {
                spaces = [];
                rooms[parsed.RoomCode] = spaces;
            }

            spaces.Add(parsed.Space);
        }

        return roomsByFloor
            .Select(floor => new HousingCatalogFloorDto(
                Code: floor.Key,
                Name: $"Floor {floor.Key}",
                Rooms: floor.Value
                    .Select(room => ToRoom(room.Key, room.Key, room.Value))
                    .ToArray()))
            .ToArray();
    }

    private static IReadOnlyList<HousingCatalogRoomDto> ParseUnitRooms(
        string prefix,
        IReadOnlyList<string> placements)
    {
        var rooms = new SortedDictionary<string, List<ParsedSpace>>(StringComparer.Ordinal);
        foreach (var placement in placements)
        {
            var parsed = ParsePlacement(prefix, placement);
            if (!rooms.TryGetValue(parsed.RoomCode, out var spaces))
            {
                spaces = [];
                rooms[parsed.RoomCode] = spaces;
            }

            spaces.Add(parsed.Space);
        }

        return rooms
            .Select(room => ToRoom(room.Key, $"Unit {room.Key}", room.Value))
            .ToArray();
    }

    private static HousingCatalogRoomDto ToRoom(
        string roomCode,
        string roomName,
        IReadOnlyList<ParsedSpace> spaces) =>
        new(
            Code: roomCode,
            Name: roomName,
            BedLocations: spaces
                .Select(space => new HousingCatalogBedLocationDto(space.Code, space.DisplayName))
                .ToArray());

    private static ParsedPlacement ParsePlacement(string prefix, string placement)
    {
        if (string.Equals(prefix, "LA", StringComparison.Ordinal))
        {
            // LA-121-A
            var parts = placement.Split('-', 3);
            if (parts.Length != 3 ||
                !string.Equals(parts[0], "LA", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(parts[1]) ||
                string.IsNullOrWhiteSpace(parts[2]))
            {
                throw new InvalidOperationException($"Invalid LA placement '{placement}'.");
            }

            var room = parts[1];
            var slot = parts[2];
            return new ParsedPlacement(
                FloorCode: room[0].ToString(),
                RoomCode: room,
                Space: new ParsedSpace(slot, $"LA{room}{slot}"));
        }

        if (UnitPrefixes.Contains(prefix))
        {
            // BA-01-3A — no physical floor; room is the two-digit unit.
            var parts = placement.Split('-', 3);
            if (parts.Length != 3 ||
                !string.Equals(parts[0], prefix, StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(parts[1]) ||
                string.IsNullOrWhiteSpace(parts[2]))
            {
                throw new InvalidOperationException($"Invalid unit placement '{placement}'.");
            }

            return new ParsedPlacement(
                FloorCode: string.Empty,
                RoomCode: parts[1],
                Space: new ParsedSpace(parts[2], placement));
        }

        if (SuitePrefixes.Contains(prefix))
        {
            // FE-309D-A
            if (!placement.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Invalid suite placement '{placement}'.");
            }

            var remainder = placement[(prefix.Length + 1)..];
            var index = 0;
            while (index < remainder.Length && char.IsDigit(remainder[index]))
            {
                index++;
            }

            if (index == 0 || index >= remainder.Length)
            {
                throw new InvalidOperationException($"Invalid suite placement '{placement}'.");
            }

            var room = remainder[..index];
            var slot = remainder[index..];
            return new ParsedPlacement(
                FloorCode: room[0].ToString(),
                RoomCode: room,
                Space: new ParsedSpace(slot, placement));
        }

        throw new InvalidOperationException($"Unsupported building prefix '{prefix}'.");
    }

    private static SanitizedDocument LoadSanitizedDocument()
    {
        var assembly = typeof(HousingCatalogService).Assembly;
        const string resourceName = "HousingApp.Application.Catalog.campus-placements-sanitized.json";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Missing embedded catalog resource '{resourceName}'.");
        using var reader = new StreamReader(stream);
        var json = reader.ReadToEnd();
        var document = JsonSerializer.Deserialize<SanitizedDocument>(json, JsonOptions)
            ?? throw new InvalidOperationException("Campus placements sanitized JSON deserialized to null.");

        if (document.Buildings.Count == 0)
        {
            throw new InvalidOperationException("Campus placements sanitized JSON contains no buildings.");
        }

        return document;
    }

    private sealed class RoomCodeComparer : IComparer<string>
    {
        public static readonly RoomCodeComparer Instance = new();

        public int Compare(string? x, string? y)
        {
            if (ReferenceEquals(x, y))
            {
                return 0;
            }

            if (x is null)
            {
                return -1;
            }

            if (y is null)
            {
                return 1;
            }

            if (int.TryParse(x, out var left) && int.TryParse(y, out var right))
            {
                return left.CompareTo(right);
            }

            return string.CompareOrdinal(x, y);
        }
    }

    private sealed record ParsedPlacement(string FloorCode, string RoomCode, ParsedSpace Space);

    private sealed record ParsedSpace(string Code, string DisplayName);

    private sealed class SanitizedDocument
    {
        public string Source { get; init; } = "";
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
