using ScanToMarkdown.Models;

namespace ScanToMarkdown.Services;

internal sealed class FileScanner
{
    private readonly FileMatcher _matcher;
    private readonly string _rootDirectory;

    public FileScanner(FileScannerParameters parameters)
    {
        _matcher = parameters.Matcher;
        _rootDirectory = parameters.RootDirectory;
    }

    public IEnumerable<string> Scan()
    {
        return Directory
            .EnumerateFiles(_rootDirectory, "*", SearchOption.AllDirectories)
            .Where(_matcher.IsMatch)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);
    }
}
