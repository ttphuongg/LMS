using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Circulation.Contracts;
using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Shared.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Circulation.Features.ReleaseCopy;

public sealed class ReleaseCopyHandler :
    IRequestHandler<ReleaseCopyCommand, CopyStatus>,
    IRequestHandler<AssignCopyToNextWaiterCommand, CopyStatus>
{
    private readonly CirculationDbContext _db;
    private readonly IMediator _mediator;

    public ReleaseCopyHandler(CirculationDbContext db, IMediator mediator)
    {
        _db = db;
        _mediator = mediator;
    }

    public Task<CopyStatus> Handle(ReleaseCopyCommand request, CancellationToken ct)
        => AssignToNextWaiterAsync(request.BookId, request.CopyId, request.ExcludeReservationId, ct);

    public Task<CopyStatus> Handle(AssignCopyToNextWaiterCommand request, CancellationToken ct)
        => AssignToNextWaiterAsync(request.BookId, request.CopyId, excludeReservationId: null, ct);

    private async Task<CopyStatus> AssignToNextWaiterAsync(
        int bookId,
        int copyId,
        long? excludeReservationId,
        CancellationToken ct)
    {
        var query = _db.Reservations
            .Where(r => r.BookId == bookId && r.Status == ReservationStatus.Waiting);

        if (excludeReservationId.HasValue)
        {
            query = query.Where(r => r.Id != excludeReservationId.Value);
        }

        var nextReservation = await query.OrderBy(r => r.ReservedAt).FirstOrDefaultAsync(ct);
        if (nextReservation is not null)
        {
            nextReservation.BookCopyId = copyId;
            nextReservation.Status = ReservationStatus.Ready;
            nextReservation.ExpiresAt = DateTime.UtcNow.AddDays(3);
            await _db.SaveChangesAsync(ct);

            await _mediator.Publish(new ReservationReadyEvent(
                nextReservation.Id,
                nextReservation.AccountId,
                nextReservation.BookCopyId,
                nextReservation.ExpiresAt), ct);

            return CopyStatus.Reserved;
        }

        // Nếu không còn hàng chờ Đặt mượn, kiểm tra hàng chờ Đặt trước (PreOrder) theo FIFO
        var nextPreOrder = await _db.PreOrders
            .Where(p => p.BookId == bookId && p.Status == PreOrderStatus.Waiting)
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .FirstOrDefaultAsync(ct);

        if (nextPreOrder is not null)
        {
            var now = DateTime.UtcNow;
            var expiresAt = now.AddHours(48);

            var reservation = new Reservation
            {
                AccountId = nextPreOrder.AccountId,
                BookId = nextPreOrder.BookId,
                BookCopyId = copyId,
                ReservedAt = now,
                ExpiresAt = expiresAt,
                Status = ReservationStatus.Ready
            };

            _db.Reservations.Add(reservation);
            await _db.SaveChangesAsync(ct);

            nextPreOrder.Status = PreOrderStatus.Converted;
            nextPreOrder.ConvertedAt = now;
            nextPreOrder.ReservationId = reservation.Id;
            await _db.SaveChangesAsync(ct);

            await _mediator.Publish(new ReservationReadyEvent(
                reservation.Id,
                reservation.AccountId,
                reservation.BookCopyId,
                reservation.ExpiresAt), ct);

            await _mediator.Publish(new PreOrderConvertedEvent(
                nextPreOrder.Id,
                reservation.Id,
                nextPreOrder.AccountId,
                nextPreOrder.BookId,
                expiresAt), ct);

            return CopyStatus.Reserved;
        }

        return CopyStatus.Available;
    }
}
