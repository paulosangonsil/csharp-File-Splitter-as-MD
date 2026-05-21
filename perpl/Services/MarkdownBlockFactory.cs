using System.Text;

namespace ScanToMarkdown.Services;

internal static class MarkdownBlockFactory
{
    public static string Create(string displayPath, string? languageTag, string content, int partNumber, int totalParts)
    {
        var builder = new StringBuilder();

        builder.AppendLine($"--- start of '{displayPath}', part {partNumber:0000} of {totalParts:0000} ---");
        builder.Append("```");
        builder.AppendLine(languageTag ?? string.Empty);
        builder.Append(content);

        if (!content.EndsWith("\n", StringComparison.Ordinal))
        {
            builder.AppendLine();
        }

        builder.AppendLine("```");
        builder.AppendLine($"--- end of '{displayPath}', part {partNumber:0000} ---");
        builder.AppendLine();

        return builder.ToString();
    }
}
