using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Billing.Features.IssueFine;
using Library.Modules.Core.Billing.Services;
using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Billing.Features.EventHandlers;

public class LoanOverdueEventHandler : INotificationHandler<LoanOverdueEvent>
{
    private readonly BillingDbContext _db;
    private readonly ISender _sender;

    public LoanOverdueEventHandler(BillingDbContext db, ISender sender)
    {
        _db = db;
        _sender = sender;
    }

    public async Task Handle(LoanOverdueEvent notification, CancellationToken ct)
    {
        var today = VietnamTime.Today();

        CopyInfo? copyInfo = null;
        if (notification.BookCopyId > 0)
        {
            var copies = await _sender.Send(new GetCopyInfosQuery([notification.BookCopyId]), ct);
            copies.TryGetValue(notification.BookCopyId, out copyInfo);
        }

        var calc = OverdueFineCalculator.Calculate(notification.DueDate, today, copyInfo?.BookValue);
        if (calc.OverdueDays <= 0 || calc.FinalAmount <= 0m) return;

        if (_db.Database.IsNpgsql())
        {
            var lockKey = OverdueFineCalculator.GetAdvisoryLockKey(notification.LoanSlipDetailId);
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock({lockKey})",
                ct);
        }

        // 1. Check active FineDetails (unified & consolidated overdue fines)
        var existingDetail = await _db.FineDetails
            .Include(d => d.Fine)
            .FirstOrDefaultAsync(d =>
                d.LoanSlipDetailId == notification.LoanSlipDetailId &&
                d.IsActive &&
                d.FineType == FineType.Overdue &&
                d.Fine.Status != FineStatus.Cancelled, ct);

        if (existingDetail != null)
        {
            // Only escalate an automated single-item unpaid fine; never mutate consolidated or settled fines
            if (existingDetail.Fine.Status == FineStatus.Unpaid)
            {
                var siblingCount = await _db.FineDetails
                    .CountAsync(d => d.FineId == existingDetail.FineId, ct);

                if (siblingCount == 1 && existingDetail.Fine.Amount < calc.FinalAmount)
                {
                    existingDetail.OverdueDays = calc.OverdueDays;
                    existingDetail.CalculatedForDate = today;
                    existingDetail.BookValueSnapshot = copyInfo?.BookValue;
                    existingDetail.CalculatedAmount = calc.FinalAmount;
                    existingDetail.Fine.Amount = calc.FinalAmount;
                    existingDetail.Fine.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync(ct);
                }
            }
            return;
        }

        // 2. Check legacy non-cancelled overdue Fines without FineDetails
        var existingLegacyFine = await _db.Fines.FirstOrDefaultAsync(f =>
            f.LoanSlipDetailId == notification.LoanSlipDetailId &&
            f.FineType == FineType.Overdue &&
            f.Status != FineStatus.Cancelled, ct);

        if (existingLegacyFine != null)
        {
            if (existingLegacyFine.Status == FineStatus.Unpaid && existingLegacyFine.Amount < calc.FinalAmount)
            {
                existingLegacyFine.Amount = calc.FinalAmount;
                existingLegacyFine.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
            }
            return;
        }

        await _sender.Send(new IssueFineRequest(
            notification.AccountId,
            notification.LoanSlipDetailId,
            null,
            FineType.Overdue,
            calc.FinalAmount,
            today.AddDays(7),
            OverdueDays: calc.OverdueDays,
            DueDateSnapshot: notification.DueDate,
            BookValueSnapshot: copyInfo?.BookValue,
            BookCopyId: notification.BookCopyId > 0 ? notification.BookCopyId : null,
            BookTitleSnapshot: copyInfo?.BookTitle,
            BarcodeSnapshot: copyInfo?.Barcode), ct);
    }
}
