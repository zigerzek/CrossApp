using Core.Domain;

namespace Api.Contracts;

/// <summary>
/// Вихідний DTO — HTTP-контракт товару. Саме його бачать curl, Scalar і (з тижня 12) Blazor.
/// Доменна сутність <see cref="Goods"/> у JSON не віддається: її приватний стан,
/// методи й службове поле Note не є частиною контракту.
/// </summary>
public sealed record ProductDto(string Id, string Sku, string Name, string Unit, int Quantity);

public static class ProductMapping
{
    public static ProductDto ToProductDto(this Goods goods)
    {
        ArgumentNullException.ThrowIfNull(goods);
        return new ProductDto(goods.Id, goods.Sku, goods.Name, goods.Unit, goods.Quantity);
    }
}
