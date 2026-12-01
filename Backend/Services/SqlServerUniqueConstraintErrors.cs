using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

internal static partial class SqlServerUniqueConstraintErrors
{
    public static bool IsUniqueViolation(DbUpdateException exception)
    {
        return exception.GetBaseException() is SqlException sqlException
            && sqlException.Errors
                .Cast<SqlError>()
                .Any(error => error.Number is 2601 or 2627);
    }

    /// <summary>
    /// True when the unique violation is on the named index or constraint. SQL Server names it in
    /// the message ("... with unique index 'IX_...'" for 2601, "... constraint 'UQ_...'" for 2627);
    /// only that quoted name is compared, never the duplicate key value that follows it, so data in
    /// the key (for example an email) cannot match. False when the name cannot be identified.
    /// </summary>
    public static bool IsUniqueViolationOf(DbUpdateException exception, string indexName)
    {
        return exception.GetBaseException() is SqlException sqlException
            && sqlException.Errors
                .Cast<SqlError>()
                .Any(error => error.Number is 2601 or 2627
                    && ViolatedIndexName(error.Message) is { } name
                    && string.Equals(name, indexName, StringComparison.Ordinal));
    }

    private static string? ViolatedIndexName(string? message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return null;
        }

        var match = IndexNamePattern().Match(message);
        return match.Success ? match.Groups["name"].Value : null;
    }

    [GeneratedRegex(@"(?:unique index|constraint) '(?<name>[^']+)'", RegexOptions.CultureInvariant)]
    private static partial Regex IndexNamePattern();
}
