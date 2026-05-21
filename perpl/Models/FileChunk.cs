namespace ScanToMarkdown.Models;

internal sealed class FileChunk
{
    public required string Content { get; init; }
    public required int PartNumber { get; init; }
    public required int TotalParts { get; init; }
}
