namespace ScanToMarkdown.Services;

internal static class MarkdownLanguageMap
{
    private static readonly Dictionary<string, string> LanguageByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".cs"] = "csharp",
        [".h"] = "c",
        [".hpp"] = "cpp",
        [".hh"] = "cpp",
        [".c"] = "c",
        [".cpp"] = "cpp",
        [".cc"] = "cpp",
        [".cxx"] = "cpp",
        [".java"] = "java",
        [".js"] = "javascript",
        [".ts"] = "typescript",
        [".json"] = "json",
        [".xml"] = "xml",
        [".html"] = "html",
        [".htm"] = "html",
        [".css"] = "css",
        [".md"] = "markdown",
        [".sql"] = "sql",
        [".py"] = "python",
        [".sh"] = "bash",
        [".yml"] = "yaml",
        [".yaml"] = "yaml"
    };

    public static string? ResolveFromFilePath(string filePath)
    {
        var extension = Path.GetExtension(filePath);
        return LanguageByExtension.TryGetValue(extension, out var language)
            ? language
            : null;
    }
}
