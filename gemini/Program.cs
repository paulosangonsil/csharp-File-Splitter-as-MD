using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

// 1. Load configuration from appsettings.json with fallback if it doesn't exist
var config = new ConfigurationBuilder()
    .SetBasePath(Directory.GetCurrentDirectory())
    .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
    .Build();

// Safe resolution without Binder package dependency
if (!int.TryParse(config["MaxMdSizeInBytes"], out int maxMdSize))
{
    maxMdSize = 28672; // 28KB by default
}

// 2. Validate command line arguments
if (args.Length < 2)
{
    Console.WriteLine("Usage: <program> <scan_path> <extensions> [output_path]");
    Console.WriteLine("Example: program.exe .\\ \".cs, .h, .cpp, .*cpp*\" .\\output");
    return;
}

string scanPath = args[0];
string extensionsInput = args[1];
string outputPath = args.Length > 2 ? args[2] : Environment.CurrentDirectory;

if (!Directory.Exists(scanPath))
{
    Console.WriteLine($"Error: The scan path '{scanPath}' was not found.");
    return;
}

// 3. Convert provided extension patterns to compiled Regex
var extPatterns = extensionsInput.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
    .Select(e => e.Trim())
    .ToList();

var regexes = extPatterns.Select(ConvertGlobToRegex).ToList();

// 4. Scan files recursively and filter
Console.WriteLine($"Scanning '{scanPath}' recursively...");
List<string> allFiles;
try
{
    allFiles = Directory.EnumerateFiles(scanPath, "*", SearchOption.AllDirectories)
        .Where(file => regexes.Any(regex => regex.IsMatch(Path.GetFileName(file))))
        .ToList();
}
catch (Exception ex)
{
    Console.WriteLine($"Error scanning directories: {ex.Message}");
    return;
}

Console.WriteLine($"Found {allFiles.Count} matching files.");

if (allFiles.Count == 0)
{
    Console.WriteLine("No files found for processing.");
    return;
}

// 5. Instantiate the sequential Markdown file writer
using var writer = new MdFileWriter(outputPath, maxMdSize);

foreach (var file in allFiles)
{
    string absoluteScanPath = Path.GetFullPath(scanPath);
    string relativePath = Path.GetRelativePath(absoluteScanPath, file).Replace('\\', '/');

    string content;
    try
    {
        content = File.ReadAllText(file, Encoding.UTF8);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error reading file '{file}': {ex.Message}. Skipping...");
        continue;
    }

    string lang = GetLanguageIdentifier(Path.GetExtension(file));
    int overhead = GetOverheadBytes(relativePath, lang);

    if (maxMdSize <= overhead)
    {
        Console.WriteLine($"Error: The size limit ({maxMdSize} bytes) is insufficient for file headers '{relativePath}'.");
        continue;
    }

    // Calculate content split (simulation)
    int currentRemainingBytes = maxMdSize - writer.CurrentFileBytes;

    // Define a reasonable minimum limit (128 bytes) to utilize the current .md file.
    // If the remaining space minus the overhead is less than that, we create a new .md directly.
    bool useCurrentFile = (currentRemainingBytes - overhead) >= 128;
    int remainingBytesForFirstPart = useCurrentFile ? (currentRemainingBytes - overhead) : (maxMdSize - overhead);

    var parts = new List<string>();
    int currentIndex = 0;

    // Determine the first part of the file
    int chars1 = GetMaxCharsFitting(content, currentIndex, remainingBytesForFirstPart);
    parts.Add(content.Substring(currentIndex, chars1));
    currentIndex += chars1;

    // Determine subsequent parts if necessary
    while (currentIndex < content.Length)
    {
        int charsNext = GetMaxCharsFitting(content, currentIndex, maxMdSize - overhead);
        if (charsNext == 0)
        {
            Console.WriteLine($"Error: Failed to split next character in file '{relativePath}'.");
            break;
        }
        parts.Add(content.Substring(currentIndex, charsNext));
        currentIndex += charsNext;
    }

    // Actual file write
    for (int i = 0; i < parts.Count; i++)
    {
        if (i == 0 && !useCurrentFile)
        {
            writer.RollOver();
        }
        else if (i > 0)
        {
            writer.RollOver();
        }

        int partNum = i + 1;
        int totalParts = parts.Count;

        string header = $"--- start of '{relativePath}', part {partNum:D4} of {totalParts:D4} ---\n";
        string blockStart = string.IsNullOrEmpty(lang) ? "```\n" : $"```{lang}\n";
        string fileContent = parts[i];
        string blockEnd = "\n```\n";
        string footer = $"--- end of '{relativePath}', part {partNum:D4} ---\n\n";

        writer.Write(header + blockStart + fileContent + blockEnd + footer);
    }
}

Console.WriteLine("Processing completed successfully.");


#region Helper Functions

// Convert provided extensions (like .cs or .*cpp*) to valid Regex patterns
static Regex ConvertGlobToRegex(string glob)
{
    string pattern = glob.Trim();
    if (pattern.StartsWith('.'))
    {
        pattern = "*" + pattern;
    }
    string escaped = Regex.Escape(pattern);
    string regex = "^" + escaped.Replace("\\*", ".*") + "$";
    return new Regex(regex, RegexOptions.IgnoreCase | RegexOptions.Compiled);
}

// Mapping of extensions to Markdown syntax tags
static string GetLanguageIdentifier(string extension)
{
    return extension.ToLowerInvariant() switch
    {
        ".cs" => "csharp",
        ".cpp" or ".hpp" or ".cc" or ".cxx" or ".h" => "cpp",
        ".java" => "java",
        ".js" => "javascript",
        ".ts" => "typescript",
        ".py" => "python",
        ".html" or ".htm" => "html",
        ".css" => "css",
        ".json" => "json",
        ".xml" or ".csproj" => "xml",
        ".sh" or ".bash" => "bash",
        ".ps1" => "powershell",
        ".md" => "markdown",
        _ => "" // No identifier if unknown
    };
}

// Calculate the exact byte overhead generated by the delimiters
static int GetOverheadBytes(string relativePath, string lang)
{
    string dummyHeader = $"--- start of '{relativePath}', part 0000 of 0000 ---\n";
    string dummyBlockStart = string.IsNullOrEmpty(lang) ? "```\n" : $"```{lang}\n";
    string dummyBlockEnd = "\n```\n";
    string dummyFooter = $"--- end of '{relativePath}', part 0000 ---\n\n";

    return Encoding.UTF8.GetByteCount(dummyHeader + dummyBlockStart + dummyBlockEnd + dummyFooter);
}

// Return the maximum number of characters from the string that fit within the byte limit without breaking multibyte characters
static int GetMaxCharsFitting(string text, int startIndex, int maxBytes)
{
    if (maxBytes <= 0) return 0;

    int low = 0;
    int high = text.Length - startIndex;
    int result = 0;

    while (low <= high)
    {
        int mid = low + (high - low) / 2;
        int byteCount = Encoding.UTF8.GetByteCount(text, startIndex, mid);

        if (byteCount <= maxBytes)
        {
            result = mid;
            low = mid + 1;
        }
        else
        {
            high = mid - 1;
        }
    }

    // Avoid truncating C# UTF-16 surrogate pairs
    if (result > 0 && result < text.Length - startIndex)
    {
        if (char.IsHighSurrogate(text[startIndex + result - 1]))
        {
            result--;
        }
    }

    return result;
}

#endregion


#region Write Management Class

class MdFileWriter : IDisposable
{
    private readonly string _outputDir;
    private readonly int _maxBytes;
    private int _fileIndex = 1;
    private string _currentFilePath = string.Empty;
    private StreamWriter? _writer;

    public int CurrentFileBytes { get; private set; }

    public MdFileWriter(string outputDir, int maxBytes)
    {
        _outputDir = outputDir;
        _maxBytes = maxBytes;
        Directory.CreateDirectory(_outputDir);
        OpenNewFile();
    }

    private void OpenNewFile()
    {
        _currentFilePath = Path.Combine(_outputDir, $"{_fileIndex:D3}.md");
        _writer = new StreamWriter(_currentFilePath, false, Encoding.UTF8);
        CurrentFileBytes = 0;
    }

    public void RollOver()
    {
        _writer?.Dispose();
        _fileIndex++;
        OpenNewFile();
    }

    public void Write(string text)
    {
        if (_writer == null) return;
        _writer.Write(text);
        _writer.Flush();
        CurrentFileBytes += Encoding.UTF8.GetByteCount(text);
    }

    public void Dispose()
    {
        _writer?.Dispose();
    }
}

#endregion
