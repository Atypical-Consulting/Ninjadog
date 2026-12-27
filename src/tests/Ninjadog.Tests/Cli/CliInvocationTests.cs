using Ninjadog.CLI;

namespace Ninjadog.Tests.Cli;

public class CliInvocationTests
{
    [Theory]
    [InlineData(true, "build")]
    [InlineData(true)]
    [InlineData(false, "build", "--json")]
    [InlineData(false, "--version")]
    [InlineData(false, "mcp")]
    public void ShowsBanner_OnlyForPeople(bool expected, params string[] args)
    {
        Assert.Equal(expected, CliInvocation.ShowsBanner(args, isOutputRedirected: false));
        Assert.False(CliInvocation.ShowsBanner(args, isOutputRedirected: true));
    }
}
