namespace ScanToMarkdown.Models;

internal sealed class AppSettings
{
    public const string SectionName = "ScanToMarkdown";
    public int MaxMarkdownSizeBytes { get; init; } = 28 * 1024;
}
