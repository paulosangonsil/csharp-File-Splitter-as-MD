using ScanToMarkdown.Services;

namespace ScanToMarkdown.Models;

internal sealed class FileScannerParameters
{
    public required string RootDirectory { get; init; }
    public required FileMatcher Matcher { get; init; }
}
