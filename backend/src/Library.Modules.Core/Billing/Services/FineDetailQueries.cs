using Library.Modules.Core.Billing.Data;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Billing.Services;

internal static class FineDetailQueries
{
    public static async Task<Dictionary<long, List<FineItemDetailDto>>> LoadByFineIdsAsync(
        BillingDbContext db,
        IReadOnlyCollection<long> fineIds,
        CancellationToken ct)
    {
        if (fineIds.Count == 0)
        {
            return [];
        }

        var rows = await db.FineDetails
            .AsNoTracking()
            .Where(d => fineIds.Contains(d.FineId))
            .OrderBy(d => d.Id)
            .Select(d => new
            {
                d.FineId,
                Dto = new FineItemDetailDto(
                    d.Id,
                    d.LoanSlipDetailId,
                    d.LoanSlipId,
                    d.BookCopyId,
                    d.BookTitleSnapshot,
                    d.BarcodeSnapshot,
                    d.LoanDateSnapshot,
                    d.DueDateSnapshot,
                    d.CalculatedForDate,
                    d.OverdueDays,
                    d.BookValueSnapshot,
                    d.DailyRateSnapshot,
                    d.CapMultiplierSnapshot,
                    d.CalculatedAmount)
            })
            .ToListAsync(ct);

        return rows
            .GroupBy(x => x.FineId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Dto).ToList());
    }
}
