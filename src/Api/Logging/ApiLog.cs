namespace Api.Logging;

public static partial class ApiLog
{
    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "База {Path}: seeder додав {Count} книг")]
    public static partial void Seeded(this ILogger logger, string path, int count);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Warning, Message = "Порушено бізнес-правило: {Message}")]
    public static partial void DomainRuleViolated(this ILogger logger, string message);
}
