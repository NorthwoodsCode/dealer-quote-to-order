using DealerQuoteToOrder.Api.Contracts;
using DealerQuoteToOrder.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>Raised when the report file holds no statement, so there is no query to run.</summary>
public sealed class VarianceReportNotWrittenException(string message) : Exception(message);

/// <summary>
/// Runs <c>reports/edi_price_variance.sql</c> as it is, with <c>@partnerId</c> (NULL for every partner), and maps its columns by name
/// onto <see cref="EdiVarianceRowResponse"/>. The query is a plain SQL file an analyst can change without a build; this class only runs it.
/// </summary>
public sealed class VarianceReport(AppDbContext db, EdiOptions options)
{
    /// <summary>Runs the report.</summary>
    /// <exception cref="VarianceReportNotWrittenException">The file holds only comments and blank lines.</exception>
    public async Task<List<EdiVarianceRowResponse>> RunAsync(string? partnerId, CancellationToken cancellationToken)
    {
        string sql = await File.ReadAllTextAsync(options.VarianceSqlPath, cancellationToken);
        if (!HasStatement(sql))
        {
            throw new VarianceReportNotWrittenException("the report query is not written yet");
        }

        return await db.Database
            .SqlQueryRaw<EdiVarianceRowResponse>(sql, new SqliteParameter("@partnerId", (object?)partnerId ?? DBNull.Value))
            .ToListAsync(cancellationToken);
    }

    private static bool HasStatement(string sql) =>
        sql.Split('\n').Any(line => line.Trim() is { Length: > 0 } trimmed && !trimmed.StartsWith("--", StringComparison.Ordinal));
}
