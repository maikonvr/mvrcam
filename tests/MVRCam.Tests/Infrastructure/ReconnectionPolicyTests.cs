using FluentAssertions;
using MVRCam.Infrastructure;
using Xunit;

namespace MVRCam.Tests.Infrastructure;

public class ReconnectionPolicyTests
{
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 5)]
    [InlineData(3, 10)]
    [InlineData(4, 15)]
    [InlineData(10, 15)]
    public void DelayFor_Returns_Expected_Seconds(int attempt, int expectedSeconds)
    {
        ReconnectionPolicy.DelayForAttempt(attempt)
            .Should().Be(TimeSpan.FromSeconds(expectedSeconds));
    }

    [Fact]
    public void DelayFor_Attempt_Below_One_Is_Treated_As_First()
    {
        ReconnectionPolicy.DelayForAttempt(0).Should().Be(TimeSpan.FromSeconds(2));
    }
}
