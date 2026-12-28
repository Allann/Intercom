using Intercom.Chat;
using Xunit;

namespace Intercom.App.Tests.Chat;

public sealed class ChatImageLayoutTests
{
    [Theory]
    [InlineData(16, 16, 16, 16)]
    [InlineData(1000, 500, 1000, 500)]
    [InlineData(2000, 1000, 1000, 500)]
    [InlineData(500, 2000, 125, 500)]
    [InlineData(2560, 1, 1000, 1)]
    public void Fit_OnlyMakesAnImageSmallerAndKeepsItsShape(int width, int height, double expectedWidth, double expectedHeight)
    {
        Assert.Equal((expectedWidth, expectedHeight), ChatImageLayout.Fit(width, height, 1000, 500));
    }
}
