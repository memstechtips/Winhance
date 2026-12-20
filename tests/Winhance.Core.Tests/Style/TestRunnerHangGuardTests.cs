using System.Text.RegularExpressions;
using FluentAssertions;
using Winhance.TestSupport;
using Xunit;

namespace Winhance.Core.Tests.Style;

// The gates run unattended over SSH. A test that hangs without a hang timeout stalls the gate with no end and no
// test name, so every test run in the runner script carries one.
public class TestRunnerHangGuardTests
{
    private static readonly string Runner = File.ReadAllText(
        Path.Combine(RepoPaths.SolutionDir(), "extras", "run-winhance-tests.ps1"));

    [Fact]
    public void DotnetTestRuns_ExecutedArguments_SetFiveMinuteHangTimeout()
    {
        HasDotnetTimeout(Runner).Should().BeTrue();
    }

    [Fact]
    public void DotnetTestRuns_TimeoutOnlyInComment_FailsGuard()
    {
        var withoutTimeout = Runner.Replace("\"--blame-hang-timeout\", \"5m\"", "");
        HasDotnetTimeout(withoutTimeout + "\n# dotnet test --blame-hang-timeout 5m").Should().BeFalse();
    }

    private static bool HasDotnetTimeout(string runner)
    {
        var code = Regex.Replace(runner, @"(?m)#.*$", "");
        var args = Regex.Match(code, @"(?ms)^\s*\$dotnetArgs\s*=\s*@\(\s*""test"",(?<args>.*?)^\s*\)");
        return args.Success
            && Regex.IsMatch(args.Groups["args"].Value, @"""--blame-hang-timeout"",\s*""5m""")
            && Regex.IsMatch(code[args.Index..], @"&\s+dotnet\s+@dotnetArgs\b");
    }

    [Fact]
    public void VstestRuns_ExecutedCommand_SetsFiveMinuteHangTimeout()
    {
        Runner.Should().MatchRegex(@"(?m)^\s*\$runOutput\s*=\s*&\s+\$vstestConsolePath\s+[^#\r\n]*""/Blame:CollectHangDump;TestTimeout=5m;");
    }
}
