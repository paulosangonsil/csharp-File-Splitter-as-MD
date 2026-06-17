namespace ScanToMarkdown.Models;

internal sealed class CommandLineOptions
{
    public required string InputPath { get; init; }
    public required string[] ExtensionPatterns { get; init; }
    public string? FilePrefix { get; init; }
    public string? OutputPath { get; init; }
    public int StartFromSequence { get; init; } = 1;
}
