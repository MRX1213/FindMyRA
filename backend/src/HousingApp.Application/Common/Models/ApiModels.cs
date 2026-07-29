namespace HousingApp.Application.Common.Models;

public class ApiError
{
    public required string Code { get; init; }
    public required string Message { get; init; }
    public string? TraceId { get; init; }
}

public class PagedResult<T>
{
    public required IReadOnlyList<T> Items { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalCount { get; init; }
    public bool HasNextPage => Page * PageSize < TotalCount;
}
