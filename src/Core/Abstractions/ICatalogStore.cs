using Core.Domain;

namespace Core.Abstractions;

[Obsolete("Синхронний контракт lab10. Api з lab11 використовує IAsyncCatalogStore. Лишається для тестів інваріантів сховища.")]
public interface ICatalogStore
{
    IReadOnlyList<Book> List();
    Book? GetById(string id);
    void Add(Book book);
    bool Update(Book book);
    bool Remove(string id);
}
