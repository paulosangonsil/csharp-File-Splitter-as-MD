using Microsoft.Extensions.Configuration;
using System.Text;

const int DefaultMaxSizeKB = 28;

// 1. Load configuration
int maxSizeKB = LoadMaxSizeKB();

// 2. Parse arguments
if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: program <scan_path> <extensions> [output_path] [start_md_index] [file_prefix]");
    Console.Error.WriteLine("Extensions: patterns separated by comma, ex: \"*.cs,*.cpp,*cpp*\"");
    Console.Error.WriteLine("start_md_index: optional number to start .md file numbering (default: 1)");
    Console.Error.WriteLine("file_prefix: optional prefix for generated files (default: empty)");
    return 1;
}

string scanPath = args[0];
string[] patterns = args[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

string outputDir = string.Empty;
int startMdIndex = 1;
string filePrefix = "";

// Parse arguments more carefully
int argIndex = 2;
while (argIndex < args.Length)
{
    if (argIndex == 2 && args.Length > argIndex)
    {
        // Check if it's a directory or a number
        if (int.TryParse(args[argIndex], out int parsedIndex) && argIndex == args.Length - 1)
        {
            // Only one argument left and it's a number - treat as start index
            startMdIndex = parsedIndex;
            outputDir = Directory.GetCurrentDirectory();
            argIndex++;
        }
        else if (Directory.Exists(args[argIndex]) || args[argIndex].Contains(Path.DirectorySeparatorChar) || args[argIndex].Contains(Path.AltDirectorySeparatorChar))
        {
            // It's a directory path
            outputDir = args[argIndex];
            argIndex++;
        }
        else
        {
            // Default output dir
            outputDir = Directory.GetCurrentDirectory();
            // Try to parse as number for start index
            if (int.TryParse(args[argIndex], out parsedIndex))
            {
                startMdIndex = parsedIndex;
                argIndex++;
            }
        }
    }
    else if (argIndex == 3 && args.Length > argIndex)
    {
        if (int.TryParse(args[argIndex], out int parsedIndex))
        {
            startMdIndex = parsedIndex;
            argIndex++;
        }
    }
    else if (argIndex == 4 && args.Length > argIndex)
    {
        filePrefix = args[argIndex];
        argIndex++;
    }
    else
    {
        // Default values for remaining parameters
        if (string.IsNullOrEmpty(outputDir))
            outputDir = Directory.GetCurrentDirectory();
        if (argIndex == 3 && int.TryParse(args[argIndex], out int parsedIndex))
        {
            startMdIndex = parsedIndex;
            argIndex++;
        }
        else
        {
            argIndex++;
        }
    }
}

// Ensure outputDir is set
if (string.IsNullOrEmpty(outputDir))
    outputDir = Directory.GetCurrentDirectory();

// If filePrefix wasn't set in the loop and we have remaining args, try to set it
if (string.IsNullOrEmpty(filePrefix) && args.Length > 4 && argIndex > 4)
{
    // Check if the last argument might be the prefix
    string lastArg = args[^1];
    if (!int.TryParse(lastArg, out _) && !Directory.Exists(lastArg) && !lastArg.Contains(Path.DirectorySeparatorChar))
    {
        filePrefix = lastArg;
    }
}

// Resolve absolute paths
scanPath = Path.GetFullPath(scanPath);
outputDir = Path.GetFullPath(outputDir);
Directory.CreateDirectory(outputDir);

// 3. Collect files
var files = new List<string>();
foreach (string pattern in patterns)
{
    try
    {
        files.AddRange(Directory.EnumerateFiles(scanPath, pattern, SearchOption.AllDirectories));
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Error scanning pattern '{pattern}': {ex.Message}");
    }
}

files = files.Distinct().OrderBy(f => f).ToList();

if (files.Count == 0)
{
    Console.WriteLine("No files found.");
    return 0;
}

// 4. Map extensions to fence language identifiers
var languageMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    { ".cs", "csharp" },
    { ".cpp", "cpp" },
    { ".c", "c" },
    { ".h", "c" },
    { ".hpp", "cpp" },
    { ".java", "java" },
    { ".py", "python" },
    { ".js", "javascript" },
    { ".ts", "typescript" },
    { ".html", "html" },
    { ".css", "css" },
    { ".json", "json" },
    { ".xml", "xml" },
    { ".md", "markdown" },
    // add others as needed
};

// 5. Processing
int mdIndex = startMdIndex;
StreamWriter? currentWriter = null;
int currentSize = 0;

try
{
    foreach (string filePath in files)
    {
        string relativePath = Path.GetRelativePath(scanPath, filePath).Replace('\\', '/');
        string extension = Path.GetExtension(filePath);
        string? fenceLanguage = languageMap.TryGetValue(extension, out string? lang) ? lang : null;

        // Read content as string (UTF-8)
        string fileContent;
        try
        {
            fileContent = File.ReadAllText(filePath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error reading '{relativePath}': {ex.Message}");
            continue;
        }

        byte[] fileBytes = Encoding.UTF8.GetBytes(fileContent);
        int fileByteCount = fileBytes.Length;
        int fileOffset = 0;

        // Calculate total number of parts
        int totalParts = CalculateTotalParts(
            fileByteCount,
            relativePath,
            fenceLanguage,
            currentSize,
            maxSizeKB * 1024,
            mdIndex
        );

        int partNum = 1;
        while (fileOffset < fileByteCount)
        {
            // If necessary, create a new .md file
            if (currentWriter == null || currentSize >= maxSizeKB * 1024)
            {
                currentWriter?.Dispose();
                string fileName = string.IsNullOrEmpty(filePrefix)
                    ? $"{mdIndex:D3}.md"
                    : $"{filePrefix}-{mdIndex:D3}.md";
                string mdFileName = Path.Combine(outputDir, fileName);
                currentWriter = new StreamWriter(mdFileName, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                currentSize = 0;
                mdIndex++;
            }

            int maxSpace = maxSizeKB * 1024 - currentSize;

            // Overhead of tags and fences for this part
            int overhead = CalculateOverhead(relativePath, partNum, totalParts, fenceLanguage);
            if (overhead >= maxSpace)
            {
                // Force new file
                currentWriter.Dispose();
                string fileName = string.IsNullOrEmpty(filePrefix)
                    ? $"{mdIndex:D3}.md"
                    : $"{filePrefix}-{mdIndex:D3}.md";
                string mdFileName = Path.Combine(outputDir, fileName);
                currentWriter = new StreamWriter(mdFileName, false, new UTF8Encoding(false));
                currentSize = 0;
                mdIndex++;
                maxSpace = maxSizeKB * 1024;
            }

            int availableForContent = maxSpace - overhead;
            int bytesToTake = Math.Min(availableForContent, fileByteCount - fileOffset);

            // Adjust to not break UTF-8 character
            int actualTake = AdjustToUtf8Boundary(fileBytes, fileOffset, bytesToTake);
            if (actualTake == 0 && bytesToTake > 0)
            {
                // Extreme case: remaining space cannot fit any complete character, move to next file
                currentWriter.Dispose();
                string fileName = string.IsNullOrEmpty(filePrefix)
                    ? $"{mdIndex:D3}.md"
                    : $"{filePrefix}-{mdIndex:D3}.md";
                string mdFileName = Path.Combine(outputDir, fileName);
                currentWriter = new StreamWriter(mdFileName, false, new UTF8Encoding(false));
                currentSize = 0;
                mdIndex++;
                continue;
            }

            string chunkContent = Encoding.UTF8.GetString(fileBytes, fileOffset, actualTake);

            // Write block
            WritePart(currentWriter, relativePath, partNum, totalParts, fenceLanguage, chunkContent);

            int blockSize = overhead + Encoding.UTF8.GetByteCount(chunkContent);
            currentSize += blockSize;
            fileOffset += actualTake;
            partNum++;

            if (currentSize >= maxSizeKB * 1024)
            {
                currentWriter.Dispose();
                currentWriter = null;
                currentSize = 0;
            }
        }
    }
}
finally
{
    currentWriter?.Dispose();
}

Console.WriteLine($"Processing completed. Files generated in: {outputDir}");
if (!string.IsNullOrEmpty(filePrefix))
    Console.WriteLine($"File prefix: {filePrefix}");
return 0;

// --- Helper methods ---

static int LoadMaxSizeKB()
{
    try
    {
        string configPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        var builder = new ConfigurationBuilder()
            .AddJsonFile(configPath, optional: true);

        var config = builder.Build();
        return int.TryParse(config["MaxMdFileSizeKB"], out int val) ? val : DefaultMaxSizeKB;
    }
    catch
    {
        return DefaultMaxSizeKB;
    }
}

static int CalculateOverhead(string relativePath, int partNum, int totalParts, string? language)
{
    string startTag = $"--- start of '{relativePath}', part {partNum:D4} of {totalParts:D4} ---\n";
    string endTag = $"--- end of '{relativePath}', part {partNum:D4} ---\n";
    string fenceOpen = language is null ? "```\n" : $"```{language}\n";
    string fenceClose = "```\n";

    return Encoding.UTF8.GetByteCount(startTag)
         + Encoding.UTF8.GetByteCount(fenceOpen)
         + Encoding.UTF8.GetByteCount(fenceClose)
         + Encoding.UTF8.GetByteCount(endTag);
}

static int CalculateTotalParts(int fileByteCount, string relativePath, string? language,
                               int currentUsedSize, int maxFileSize, int currentMdIndex)
{
    // Simulate the split to get the exact number of parts.
    // Since the overhead depends on the total number, we iterate until it stabilizes.
    int estimatedParts = 1;
    while (true)
    {
        var (parts, _) = SimulateSplit(fileByteCount, relativePath, language,
                                       currentUsedSize, maxFileSize, currentMdIndex, estimatedParts);
        if (parts == estimatedParts)
            return parts;
        estimatedParts = parts;
    }
}

static (int parts, List<int> chunkSizes) SimulateSplit(int fileByteCount, string relativePath, string? language,
                                                       int initialUsed, int maxSize, int startMdIndex,
                                                       int totalPartsCandidate)
{
    var chunks = new List<int>();
    int remaining = fileByteCount;
    int currentRemaining = maxSize - initialUsed;
    int partNum = 1;

    while (remaining > 0)
    {
        if (currentRemaining <= 0)
        {
            currentRemaining = maxSize;
        }

        int overhead = CalculateOverhead(relativePath, partNum, totalPartsCandidate, language);
        while (overhead >= currentRemaining)
        {
            // overhead doesn't fit -> next .md
            currentRemaining = maxSize;
        }

        int maxContent = currentRemaining - overhead;
        int take = Math.Min(maxContent, remaining);
        if (take == 0)
        {
            // no progress -> force new file (should not occur)
            currentRemaining = maxSize;
            continue;
        }

        chunks.Add(take);
        remaining -= take;
        currentRemaining -= (overhead + take);
        partNum++;
    }

    return (partNum - 1, chunks);
}

static int AdjustToUtf8Boundary(byte[] bytes, int offset, int maxBytes)
{
    if (maxBytes <= 0) return 0;
    int end = offset + maxBytes;
    if (end > bytes.Length) end = bytes.Length;

    int lastByte = end - 1;
    while (lastByte >= offset && (bytes[lastByte] & 0xC0) == 0x80)
        lastByte--;

    if (lastByte < offset)
        return 0; // all are continuation bytes (uncommon)

    int charLen = Utf8CharLength(bytes[lastByte]);
    if (lastByte + charLen <= end)
        return (lastByte + charLen) - offset;
    else
        return lastByte - offset;
}

static int Utf8CharLength(byte firstByte)
{
    if ((firstByte & 0x80) == 0) return 1;
    if ((firstByte & 0xE0) == 0xC0) return 2;
    if ((firstByte & 0xF0) == 0xE0) return 3;
    if ((firstByte & 0xF8) == 0xF0) return 4;
    throw new ArgumentException("Invalid UTF-8 leading byte");
}

static void WritePart(StreamWriter writer, string relativePath, int part, int total,
                      string? language, string content)
{
    writer.WriteLine($"--- start of '{relativePath}', part {part:D4} of {total:D4} ---");
    writer.WriteLine(language is null ? "```" : $"```{language}");
    writer.Write(content);
    if (!content.EndsWith('\n'))
        writer.WriteLine();
    writer.WriteLine("```");
    writer.WriteLine($"--- end of '{relativePath}', part {part:D4} ---");
}

