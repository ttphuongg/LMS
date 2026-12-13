using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.ProcessDueSoonLoans;

/// <summary>
/// Quét các khoản mượn sách sắp đến hạn trả trong vòng 1 - 5 ngày tới và phát sự kiện LoanDueSoonEvent.
/// </summary>
public sealed class ProcessDueSoonLoansHandler : IRequestHandler<ProcessDueSoonLoansCommand, int>
{
    private readonly CirculationDbContext _db;
    private readonly IMediator _mediator;

    public ProcessDueSoonLoansHandler(CirculationDbContext db, IMediator mediator)
    {
        _db = db;
        _mediator = mediator;
    }

    public async Task<int> Handle(ProcessDueSoonLoansCommand request, CancellationToken ct)
    {
        var policy = await _mediator.Send(new GetLibraryPolicyQuery(), ct);
        var today = VietnamTime.Today();
        var minDueDate = today.AddDays(1);
        var maxDueDate = today.AddDays(policy.DueSoonRemindDays);

        var dueSoonDetails = await _db.LoanSlipDetails
            .Include(d => d.LoanSlip)
            .Where(d => d.Status == LoanDetailStatus.Borrowing &&
                        d.LoanSlip.Status == LoanStatus.Borrowing &&
                        ((d.DueDate != null && d.DueDate >= minDueDate && d.DueDate <= maxDueDate) ||
                         (d.DueDate == null && d.LoanSlip.DueDate >= minDueDate && d.LoanSlip.DueDate <= maxDueDate)))
            .ToListAsync(ct);

        foreach (var detail in dueSoonDetails)
        {
            var dueDate = detail.DueDate ?? detail.LoanSlip.DueDate;
            var daysUntilDue = dueDate.DayNumber - today.DayNumber;

            await _mediator.Publish(new LoanDueSoonEvent(
                detail.Id,
                detail.LoanSlip.AccountId,
                detail.BookCopyId,
                dueDate,
                daysUntilDue), ct);
        }

        return dueSoonDetails.Count;
    }
}

