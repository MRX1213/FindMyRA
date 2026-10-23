namespace HousingApp.Application.DTOs.Housing;

public record HousingCatalogResponse(
    bool IsAvailable,
    string Status,
    string Message,
    IReadOnlyList<HousingCatalogHouseDto> Houses);

public record HousingCatalogHouseDto(
    string Code,
    string Name,
    string ClassStanding,
    IReadOnlyList<HousingCatalogFloorDto> Floors,
    IReadOnlyList<HousingCatalogRoomDto> Rooms);

public record HousingCatalogFloorDto(
    string Code,
    string Name,
    IReadOnlyList<HousingCatalogRoomDto> Rooms);

public record HousingCatalogRoomDto(
    string Code,
    string Name,
    IReadOnlyList<HousingCatalogBedLocationDto> BedLocations);

public record HousingCatalogBedLocationDto(
    string Code,
    string Name);
