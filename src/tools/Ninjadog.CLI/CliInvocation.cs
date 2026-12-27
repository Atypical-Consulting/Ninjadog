namespace Ninjadog.CLI;

/// <summary>
/// Classifies command lines by what they may print.
/// </summary>
public static class CliInvocation
{
    /// <summary>
    /// Determines whether to print the banner. Standard output must stay clean when something other than a person
    /// reads it: a pipe, a JSON consumer or a client of the "mcp" stdio server.
    /// </summary>
    /// <param name="args">The raw command-line arguments.</param>
    /// <param name="isOutputRedirected">Whether standard output is redirected.</param>
    /// <returns><see langword="true"/> when the banner should be printed; otherwise, <see langword="false"/>.</returns>
    public static bool ShowsBanner(string[] args, bool isOutputRedirected)
    {
        ArgumentNullException.ThrowIfNull(args);

        return !isOutputRedirected
            && !args.Contains("--json")
            && !args.Contains("--version")
            && args.FirstOrDefault() != "mcp";
    }
}
