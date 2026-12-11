using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Edi.X12;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>
/// Hands out the interchange, group and transaction control numbers of outbound documents, one counter per partner and kind, starting
/// at 1. The increment is part of the caller's transaction, so a number is used exactly when the document row that carries it commits.
/// </summary>
public sealed class EdiControlNumberService(AppDbContext db)
{
    private const string Interchange = "ISA";
    private const string Group = "GS";
    private const string Transaction = "ST";

    /// <summary>Takes the next three numbers for a partner. Call it inside the transaction that stores the document.</summary>
    public async Task<ControlNumbers> AllocateAsync(string partnerId, CancellationToken cancellationToken)
    {
        long isa = await TakeAsync(partnerId, Interchange, 1, cancellationToken);
        long gs = await TakeAsync(partnerId, Group, 1, cancellationToken);
        long st = await TakeAsync(partnerId, Transaction, 1, cancellationToken);
        return new ControlNumbers(isa, gs, st);
    }

    /// <summary>Takes <paramref name="count"/> consecutive values of one counter and returns the first.</summary>
    internal async Task<long> TakeAsync(string partnerId, string kind, int count, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlAsync(
            $"INSERT OR IGNORE INTO EdiControlNumbers (PartnerId, Kind, Next) VALUES ({partnerId}, {kind}, 1)",
            cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"UPDATE EdiControlNumbers SET Next = Next + {count} WHERE PartnerId = {partnerId} AND Kind = {kind}",
            cancellationToken);
        long next = await db.EdiControlNumbers.AsNoTracking()
            .Where(counter => counter.PartnerId == partnerId && counter.Kind == kind)
            .Select(counter => counter.Next)
            .SingleAsync(cancellationToken);
        return next - count;
    }
}
