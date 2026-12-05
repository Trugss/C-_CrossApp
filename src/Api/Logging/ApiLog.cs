namespace Api.Logging;

public static partial class ApiLog
{
    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "База {Path}: seeder додав {Count} книг")]
    public static partial void Seeded(this ILogger logger, string path, int count);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Warning, Message = "Порушено бізнес-правило: {Message}")]
    public static partial void DomainRuleViolated(this ILogger logger, string message);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Information, Message = "База {Path}: застосовано міграцій {Count} ({Names})")]
    public static partial void Migrated(this ILogger logger, string path, int count, string names);
}
