using Winhance.UI.Features.Common.Utilities;
using Xunit;

namespace Winhance.UI.Tests.Utilities;

public class TerminalLineClassifierTests
{
    [Theory]
    [InlineData("Feature Name : IIS-HttpErrors", false)]
    [InlineData("State : Disabled", false)]
    [InlineData("Error: 0x800f081f", true)]
    [InlineData("[DISM] The operation failed.", true)]
    [InlineData("ERROR: Could not enable IIS-HttpErrors", true)]
    public void IsErrorLine_DismOutput_DistinguishesFeatureNamesFromFailures(string line, bool expected)
    {
        Assert.Equal(expected, TerminalLineClassifier.IsErrorLine(line));
    }
}
