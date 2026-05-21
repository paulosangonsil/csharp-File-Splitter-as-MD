namespace ScanToMarkdown.Models;

internal sealed class MarkdownDocumentState
{
    public required FileStream Stream { get; init; }
    public required StreamWriter Writer { get; init; }
    public required string FilePath { get; init; }
    public required int Sequence { get; init; }
}
