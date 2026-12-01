using Core.Domain;
using Core.Storage;
using Xunit;

namespace Core.Tests;

// Лаб. 10: сховище-Singleton в Api мусить витримувати паралельні HTTP-запити.
public sealed class SynchronizedCatalogStoreTests
{
    [Fact]
    public async Task ParallelAdds_AreAllStored()
    {
        var store = new SynchronizedCatalogStore(new InMemoryCatalogStore());

        await Task.WhenAll(Enumerable.Range(1, 200).Select(i => Task.Run(() =>
            store.Add(Goods.Create($"P-{i:000}", $"SKU-P{i}", $"Товар {i}", "шт", i)))));

        Assert.Equal(200, store.List().Count);
    }

    [Fact]
    public async Task ParallelAddAndRemove_KeepsStoreConsistent()
    {
        var store = new SynchronizedCatalogStore(new InMemoryCatalogStore());
        for (int i = 0; i < 100; i++)
            store.Add(Goods.Create($"R-{i}", $"SKU-R{i}", "Товар", "шт", 1));

        await Task.WhenAll(Enumerable.Range(0, 100).Select(i => Task.Run(() => store.Remove($"R-{i}"))));

        Assert.Empty(store.List());
    }

    [Fact]
    public void Decorator_KeepsInnerStoreRules()
    {
        var store = new SynchronizedCatalogStore(new InMemoryCatalogStore());
        store.Add(Goods.Create("D-1", "SKU-D", "Товар", "шт", 1));

        Assert.Throws<InvalidOperationException>(() => store.Add(Goods.Create("D-1", "SKU-X", "Інший", "шт", 1)));
        Assert.Null(store.GetById("missing"));
        Assert.False(store.Remove("missing"));
    }
}
