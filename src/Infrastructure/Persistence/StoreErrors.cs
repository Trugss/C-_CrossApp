using Core;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

internal static class StoreErrors
{
    public const int SqliteConstraint = 19;

    public static DomainException DuplicateIsbn(string isbn, string otherId) =>
        new($"Книга з ISBN {isbn} уже є в каталозі (id='{otherId}')");

    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqliteException { SqliteErrorCode: SqliteConstraint };

    public static DomainException UniqueViolation(string isbn, DbUpdateException ex) =>
        new($"Книга з ISBN {isbn} або таким id уже є в каталозі", ex);
}
