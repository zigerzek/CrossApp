namespace Api.Contracts;

/// <summary>
/// Вхідний DTO для POST і PUT. Id у тілі немає: для POST його генерує сервер,
/// для PUT він береться з маршруту. Правила перевірки — у <c>Validation/SaveProductRequestValidator</c>.
/// Рядки допускають null, бо клієнт може пропустити поле; це ловить валідатор, а не NullReferenceException.
/// </summary>
public sealed record SaveProductRequest(string? Sku, string? Name, string? Unit, int Quantity);
