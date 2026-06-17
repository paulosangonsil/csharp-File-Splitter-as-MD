namespace ScanToMarkdown.Models;

internal sealed class MarkdownBatchWriterParameters
{
    public required string OutputDirectory { get; init; }
    public required int MaxMarkdownSizeBytes { get; init; }
    public required string RootInputDirectory { get; init; }
    public int StartFromSequence { get; init; } = 1;
    public string? FilePrefix { get; init; }
}
