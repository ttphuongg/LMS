using Library.Modules.Core.Circulation.Data;
using Library.Modules.Core.Shared.Events;

namespace Library.Modules.Core.Circulation.Services;

public static class ReservationQueue
{
    public static readonly TimeSpan PickupWindow = TimeSpan.FromHours(48);

    public static ReservationReadyEvent ToReadyEvent(Reservation r) =>
        new(r.Id, r.AccountId, r.BookCopyId, r.ExpiresAt);
}
