using DealerQuoteToOrder.Api.Data;
using DealerQuoteToOrder.Edi.Labels;
using DealerQuoteToOrder.Edi.Partners;
using Microsoft.EntityFrameworkCore;

namespace DealerQuoteToOrder.Api.Edi;

/// <summary>Assigns SSCC-18 numbers to packs from the partner's GS1 company prefix and a per-partner serial that starts at 1.</summary>
public sealed class SsccAllocator(AppDbContext db)
{
    /// <summary>Builds one SSCC per pack. Call it inside the transaction that stores the shipment, so a failure leaves no serial used.</summary>
    public async Task<IReadOnlyList<string>> AllocateAsync(PartnerProfile profile, int count, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        string partnerId = profile.Id;
        await db.Database.ExecuteSqlAsync($"INSERT OR IGNORE INTO EdiSsccSerials (PartnerId, Next) VALUES ({partnerId}, 1)", cancellationToken);
        await db.Database.ExecuteSqlAsync($"UPDATE EdiSsccSerials SET Next = Next + {count} WHERE PartnerId = {partnerId}", cancellationToken);
        long next = await db.EdiSsccSerials.AsNoTracking().Where(serial => serial.PartnerId == partnerId).Select(serial => serial.Next).SingleAsync(cancellationToken);
        long first = next - count;
        char extension = profile.ShipNotice.ExtensionDigit[0];
        return [.. Enumerable.Range(0, count).Select(offset => Sscc18.Build(extension, profile.ShipNotice.Gs1CompanyPrefix, first + offset))];
    }
}
