namespace Contracts;

public static class BookSort
{
    public const string Default = "author";

    public static readonly IReadOnlyDictionary<string, string> Options = new Dictionary<string, string>
    {
        ["author"] = "Автор (А-Я)",
        ["-author"] = "Автор (Я-А)",
        ["title"] = "Назва (А-Я)",
        ["-title"] = "Назва (Я-А)",
        ["year"] = "Рік (старіші)",
        ["-year"] = "Рік (новіші)",
        ["copies"] = "Примірників (менше)",
        ["-copies"] = "Примірників (більше)"
    };

    public static bool IsValid(string? sort) => string.IsNullOrWhiteSpace(sort) || Options.ContainsKey(sort.Trim());
}
