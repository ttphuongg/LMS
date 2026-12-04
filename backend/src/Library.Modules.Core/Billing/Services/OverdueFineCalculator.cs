namespace Library.Modules.Core.Billing.Services;

public sealed record OverdueFineCalculationResult(
    int OverdueDays,
    decimal DailyRate,
    decimal CapMultiplier,
    decimal RawAmount,
    decimal? CapAmount,
    decimal FinalAmount,
    bool IsCapped
);

/// <summary>
/// Shared overdue fine formula (Điều 7 Quy chế Domus Libri):
/// 5.000 VND/day, capped at 150% of BookValue only when BookValue &gt; 0.
/// </summary>
public static class OverdueFineCalculator
{
    public const decimal DefaultDailyRate = 5000m;
    public const decimal DefaultCapMultiplier = 1.5m;
    private const long AdvisoryLockMask = 0x46494E45_00000000L; // 'FINE' namespace

    public static long GetAdvisoryLockKey(long loanSlipDetailId)
        => unchecked(AdvisoryLockMask ^ loanSlipDetailId);

    public static OverdueFineCalculationResult Calculate(
        DateOnly effectiveDueDate,
        DateOnly referenceDate,
        decimal? bookValue)
    {
        var overdueDays = referenceDate.DayNumber - effectiveDueDate.DayNumber;
        return CalculateFromDays(overdueDays, bookValue);
    }

    public static OverdueFineCalculationResult CalculateFromDays(
        int overdueDays,
        decimal? bookValue)
    {
        decimal? capAmount = bookValue is > 0m
            ? decimal.Round(bookValue.Value * DefaultCapMultiplier, 2, MidpointRounding.AwayFromZero)
            : null;

        if (overdueDays <= 0)
        {
            return new OverdueFineCalculationResult(
                OverdueDays: 0,
                DailyRate: DefaultDailyRate,
                CapMultiplier: DefaultCapMultiplier,
                RawAmount: 0m,
                CapAmount: capAmount,
                FinalAmount: 0m,
                IsCapped: false);
        }

        var rawAmount = overdueDays * DefaultDailyRate;
        var isCapped = capAmount.HasValue && rawAmount > capAmount.Value;
        var finalAmount = isCapped ? capAmount!.Value : rawAmount;

        return new OverdueFineCalculationResult(
            OverdueDays: overdueDays,
            DailyRate: DefaultDailyRate,
            CapMultiplier: DefaultCapMultiplier,
            RawAmount: rawAmount,
            CapAmount: capAmount,
            FinalAmount: finalAmount,
            IsCapped: isCapped);
    }
}
