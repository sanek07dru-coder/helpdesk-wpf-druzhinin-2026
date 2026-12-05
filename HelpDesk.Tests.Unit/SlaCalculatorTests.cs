using HelpDesk.Core;
using Xunit;

namespace HelpDesk.Tests.Unit;

public sealed class SlaCalculatorTests
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 5, 23, 59, 59, TimeSpan.FromHours(5));

    [Theory]
    [InlineData(Priority.Low, 72)]
    [InlineData(Priority.Normal, 24)]
    [InlineData(Priority.High, 8)]
    [InlineData(Priority.Critical, 4)]
    public void CalculateSlaDeadline_KnownPriority_AddsExpectedHours(Priority priority, int hours)
    {
        // Arrange
        var calculator = new SlaCalculator();

        // Act
        var deadline = calculator.CalculateSlaDeadline(CreatedAt, priority);

        // Assert
        Assert.Equal(CreatedAt.ToUniversalTime().AddHours(hours), deadline.ToUniversalTime());
    }

    [Theory]
    [InlineData(239, false)]
    [InlineData(240, false)]
    [InlineData(241, true)]
    public void IsOverdue_CriticalBoundary_ReportsStrictOverdue(int minutes, bool expected)
    {
        // Arrange
        var calculator = new SlaCalculator();
        var now = CreatedAt.ToUniversalTime().AddMinutes(minutes);

        // Act
        var result = calculator.IsOverdue(CreatedAt, Priority.Critical, now);

        // Assert
        Assert.Equal(expected, result);
    }
}
