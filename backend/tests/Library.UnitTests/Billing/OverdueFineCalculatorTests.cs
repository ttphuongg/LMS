using FluentAssertions;
using Library.Modules.Core.Billing.Services;
using Library.Modules.Core.Circulation.Data;

namespace Library.UnitTests.Billing;

public class OverdueFineCalculatorTests
{
    [Fact]
    public void Calculate_Should_Return_Zero_When_Not_Overdue()
    {
        var due = new DateOnly(2026, 12, 5);
        var today = new DateOnly(2026, 12, 5);

        var result = OverdueFineCalculator.Calculate(due, today, 100000m);

        result.OverdueDays.Should().Be(0);
        result.FinalAmount.Should().Be(0m);
        result.IsCapped.Should().BeFalse();
    }

    [Fact]
    public void Calculate_Should_Multiply_By_5000_When_Below_BookValue_Cap()
    {
        var due = new DateOnly(2026, 12, 1);
        var today = new DateOnly(2026, 12, 5); // 4 days

        var result = OverdueFineCalculator.Calculate(due, today, 100000m); // cap = 150000m

        result.OverdueDays.Should().Be(4);
        result.RawAmount.Should().Be(20000m);
        result.CapAmount.Should().Be(150000m);
        result.FinalAmount.Should().Be(20000m);
        result.IsCapped.Should().BeFalse();
    }

    [Fact]
    public void Calculate_Should_Cap_At_150_Percent_Of_BookValue()
    {
        var due = new DateOnly(2026, 10, 1);
        var today = new DateOnly(2026, 12, 1); // 61 days -> 305,000 raw

        var result = OverdueFineCalculator.Calculate(due, today, 100000m); // cap = 150,000

        result.OverdueDays.Should().Be(61);
        result.RawAmount.Should().Be(305000m);
        result.CapAmount.Should().Be(150000m);
        result.FinalAmount.Should().Be(150000m);
        result.IsCapped.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.0)]
    [InlineData(-50000.0)]
    public void Calculate_Should_Not_Cap_When_BookValue_Is_Null_Or_NonPositive(double? rawBookValue)
    {
        decimal? bookValue = rawBookValue.HasValue ? Convert.ToDecimal(rawBookValue.Value) : null;
        var due = new DateOnly(2026, 11, 1);
        var today = new DateOnly(2026, 12, 1); // 30 days -> 150,000

        var result = OverdueFineCalculator.Calculate(due, today, bookValue);

        result.CapAmount.Should().BeNull();
        result.IsCapped.Should().BeFalse();
        result.FinalAmount.Should().Be(150000m);
    }

    [Fact]
    public void LoanSlipDetail_GetEffectiveDueDate_Should_Respect_Latest_Approved_Renewal()
    {
        var detail = new LoanSlipDetail
        {
            DueDate = null,
            LoanSlip = new LoanSlip { DueDate = new DateOnly(2026, 11, 10) },
            Renewals =
            [
                new Renewal { Status = RenewalStatus.Pending, NewDueDate = new DateOnly(2026, 12, 20) },
                new Renewal { Status = RenewalStatus.Rejected, NewDueDate = new DateOnly(2026, 12, 25) },
                new Renewal { Status = RenewalStatus.Approved, NewDueDate = new DateOnly(2026, 11, 24) },
                new Renewal { Status = RenewalStatus.Approved, NewDueDate = new DateOnly(2026, 12, 1) },
            ]
        };

        detail.GetEffectiveDueDate().Should().Be(new DateOnly(2026, 12, 1));
    }
}
