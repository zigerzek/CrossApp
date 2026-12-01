using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

/// <summary>
/// Декоратор, що робить будь-яке <see cref="ICatalogStore"/> потокобезпечним.
/// Потрібен, коли сховище зареєстроване в DI як Singleton (лаб. 10, Api):
/// HTTP-запити опрацьовуються паралельно, а Dictionary всередині сховищ — ні.
/// Кожна операція виконується під одним lock, тому «перевірка + зміна» не перемежовуються.
/// </summary>
public sealed class SynchronizedCatalogStore(ICatalogStore inner) : ICatalogStore
{
    private readonly ICatalogStore _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly object _gate = new(); // Core також збирається під net8.0, тому не System.Threading.Lock

    public IReadOnlyList<Goods> List() { lock (_gate) return _inner.List(); }
    public Goods? GetById(string id) { lock (_gate) return _inner.GetById(id); }
    public void Add(Goods item) { lock (_gate) _inner.Add(item); }
    public void Update(Goods item) { lock (_gate) _inner.Update(item); }
    public bool Remove(string id) { lock (_gate) return _inner.Remove(id); }
}
