using System.Text.RegularExpressions;
using ScanToMarkdown.Models;

namespace ScanToMarkdown.Services;

internal sealed class FileMatcher
{
    private readonly string[] _patterns;

    public FileMatcher(FileMatcherParameters parameters)
    {
        _patterns = parameters.RawPatterns
            .Select(NormalizePattern)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public bool IsMatch(string filePath)
    {
        var fileName = Path.GetFileName(filePath);
        var extension = Path.GetExtension(filePath);

        return _patterns.Any(pattern => MatchesPattern(pattern, fileName, extension));
    }

    private static string NormalizePattern(string pattern)
    {
        return pattern.Trim();
    }

    private static bool MatchesPattern(string pattern, string fileName, string extension)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return false;
        }

        if (pattern == "*" || pattern == ".*" || pattern == "*.*")
        {
            return true;
        }

        if (!pattern.Contains('*'))
        {
            return extension.Equals(pattern, StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(pattern, StringComparison.OrdinalIgnoreCase);
        }

        var regexPattern = $"^{Regex.Escape(pattern).Replace("\\*", ".*")}$";
        return Regex.IsMatch(fileName, regexPattern, RegexOptions.IgnoreCase)
            || Regex.IsMatch(extension, regexPattern, RegexOptions.IgnoreCase);
    }
}
