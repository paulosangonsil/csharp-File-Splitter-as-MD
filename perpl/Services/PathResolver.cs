using ScanToMarkdown.Models;

namespace ScanToMarkdown.Services;

internal sealed class PathResolver
{
    private readonly string _invocationDirectory;

    public PathResolver(PathResolverParameters parameters)
    {
        _invocationDirectory = parameters.InvocationDirectory;
    }

    public string ResolveInputDirectory(string inputPath)
    {
        var candidate = string.IsNullOrWhiteSpace(inputPath)
            ? _invocationDirectory
            : inputPath;

        return Path.GetFullPath(candidate, _invocationDirectory);
    }

    public string ResolveOutputDirectory(string? outputPath)
    {
        var candidate = string.IsNullOrWhiteSpace(outputPath)
            ? _invocationDirectory
            : outputPath!;

        return Path.GetFullPath(candidate, _invocationDirectory);
    }
}
