using HelpDesk.Core;
using Xunit;

namespace HelpDesk.Tests.Unit;

public sealed class StatusTransitionValidatorTests
{
    // Rows and columns follow the order in the assignment: New, InProgress, Resolved, Closed, Cancelled.
    public static IEnumerable<object[]> Matrix()
    {
        bool[][] expected =
        [
            [false, true,  false, false, true],
            [false, false, true,  false, true],
            [false, false, false, true,  false],
            [false, false, false, false, false],
            [false, false, false, false, false]
        ];
        var statuses = Enum.GetValues<Status>();
        for (var from = 0; from < statuses.Length; from++)
        for (var to = 0; to < statuses.Length; to++)
            yield return [statuses[from], statuses[to], expected[from][to]];
    }

    [Theory]
    [MemberData(nameof(Matrix))]
    public void IsTransitionAllowed_StatusPair_MatchesMatrix(Status from, Status to, bool expected)
    {
        // Arrange
        var validator = new StatusTransitionValidator();

        // Act
        var result = validator.IsTransitionAllowed(from, to);

        // Assert
        Assert.Equal(expected, result);
    }
}
