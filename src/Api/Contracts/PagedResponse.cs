namespace Api.Contracts;

/// <summary>Сторінка результатів (дод. завдання 1): { items, total, page, pageSize }.</summary>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
