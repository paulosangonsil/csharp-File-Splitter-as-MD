using System.Text;
using Microsoft.Extensions.Configuration;

// ─── Configuration ────────────────────────────────────────────────────────────

var invocationDir = Directory.GetCurrentDirectory();

var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .Build();

int maxMdBytes = config.GetValue<int>("MaxMdSizeBytes", 28 * 1024); // default 28 KB

// ─── Argument parsing ─────────────────────────────────────────────────────────

if (args.Length < 2)
{
    Console.Error.WriteLine("""
        Usage: CodeDumper <scan-path> <ext1[,ext2,...]> [output-path] [start-index]

        Examples:
          CodeDumper ./src .cs,.h,.cpp ./out
          CodeDumper ./src .cs,.h,.cpp ./out 5   <- começa em 005.md
          CodeDumper C:\project .*cpp*
        """);
    return 1;
}

string scanPath = Path.GetFullPath(args[0]);
string[] rawExts = args[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
string outputDir = args.Length >= 3 ? Path.GetFullPath(args[2]) : invocationDir;

// Último argumento opcional: número sequencial inicial dos .md (≥ 1)
int mdStartIndex = 1;
if (args.Length >= 4 && int.TryParse(args[^1], out int parsedStart) && parsedStart >= 1)
    mdStartIndex = parsedStart;

if (!Directory.Exists(scanPath))
{
    Console.Error.WriteLine($"[ERROR] Scan path not found: {scanPath}");
    return 2;
}

Directory.CreateDirectory(outputDir);

// ─── Extension matching ───────────────────────────────────────────────────────

// Patterns may include wildcards (e.g. .*cpp*) — convert to simple Regex-free glob
bool MatchesAnyExtension(string filePath)
{
    var ext = Path.GetExtension(filePath); // includes the dot, e.g. ".cpp"
    var filename = Path.GetFileName(filePath);

    foreach (var pattern in rawExts)
    {
        // Normalise: if the pattern doesn't start with '.' treat it as bare ext
        var p = pattern.StartsWith('.') ? pattern : '.' + pattern;

        if (p.Contains('*') || p.Contains('?'))
        {
            // Convert glob to a simple match against the full filename
            if (GlobMatch(p, ext) || GlobMatch(p, filename))
                return true;
        }
        else
        {
            if (string.Equals(ext, p, StringComparison.OrdinalIgnoreCase))
                return true;
        }
    }
    return false;
}

static bool GlobMatch(string pattern, string input)
{
    // Classic DP glob match — handles * and ?
    int p = 0, s = 0, starPos = -1, match = 0;
    while (s < input.Length)
    {
        if (p < pattern.Length && (pattern[p] == '?' || char.ToLowerInvariant(pattern[p]) == char.ToLowerInvariant(input[s])))
        { p++; s++; }
        else if (p < pattern.Length && pattern[p] == '*')
        { starPos = p++; match = s; }
        else if (starPos != -1)
        { p = starPos + 1; s = ++match; }
        else return false;
    }
    while (p < pattern.Length && pattern[p] == '*') p++;
    return p == pattern.Length;
}

// ─── Language identifier for Markdown fences ─────────────────────────────────

static string FenceLang(string filePath)
{
    var ext = Path.GetExtension(filePath).ToLowerInvariant();
    return ext switch
    {
        ".cs" => "csharp",
        ".cpp" or ".cc" or ".cxx" => "cpp",
        ".c" => "c",
        ".h" or ".hpp" => "cpp",
        ".java" => "java",
        ".py" => "python",
        ".js" => "javascript",
        ".ts" => "typescript",
        ".go" => "go",
        ".rs" => "rust",
        ".rb" => "ruby",
        ".php" => "php",
        ".swift" => "swift",
        ".kt" => "kotlin",
        ".fs" => "fsharp",
        ".vb" => "vbnet",
        ".sh" or ".bash" => "bash",
        ".ps1" => "powershell",
        ".sql" => "sql",
        ".json" => "json",
        ".xml" => "xml",
        ".yaml" or ".yml" => "yaml",
        ".html" or ".htm" => "html",
        ".css" => "css",
        ".md" => "markdown",
        _ => string.Empty   // unknown → plain text, no lang tag
    };
}

// ─── File discovery ───────────────────────────────────────────────────────────

var files = Directory
    .EnumerateFiles(scanPath, "*", SearchOption.AllDirectories)
    .Where(MatchesAnyExtension)
    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
    .ToList();

if (files.Count == 0)
{
    Console.WriteLine("[INFO] No matching files found.");
    return 0;
}

Console.WriteLine($"[INFO] Found {files.Count} file(s). Max .md size: {maxMdBytes} bytes. Starting index: {mdStartIndex:D3}.");

// ─── Writer state ─────────────────────────────────────────────────────────────

int mdIndex = mdStartIndex;
int currentSize = 0;
StreamWriter? writer = null;

StreamWriter OpenNextMd()
{
    writer?.Flush();
    writer?.Dispose();
    var path = Path.Combine(outputDir, $"{mdIndex:D3}.md");
    mdIndex++;
    currentSize = 0;
    Console.WriteLine($"[INFO] Opening {path}");
    return new StreamWriter(path, append: false, Encoding.UTF8);
}

void EnsureWriter()
{
    if (writer is null || currentSize >= maxMdBytes)
        writer = OpenNextMd();
}

// ─── Write helper: writes a chunk, respecting the size limit ─────────────────
// Returns any bytes that didn't fit (empty if everything was written).

void WriteChunk(string text)
{
    var bytes = Encoding.UTF8.GetBytes(text);
    int offset = 0;

    while (offset < bytes.Length)
    {
        EnsureWriter();
        int available = maxMdBytes - currentSize;
        if (available <= 0) { writer = OpenNextMd(); available = maxMdBytes; }

        int take = Math.Min(available, bytes.Length - offset);
        writer!.Write(Encoding.UTF8.GetString(bytes, offset, take));
        currentSize += take;
        offset += take;
    }
}

// ─── Per-file processing ──────────────────────────────────────────────────────

foreach (var absPath in files)
{
    var relPath = Path.GetRelativePath(scanPath, absPath).Replace('\\', '/');
    var lang = FenceLang(absPath);

    string content;
    try { content = File.ReadAllText(absPath, Encoding.UTF8); }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[WARN] Cannot read '{absPath}': {ex.Message}");
        continue;
    }

    // ── Pre-calculate how many .md parts this file will need ─────────────────
    // We build the full annotated text for the file, then split it.
    // Header/footer per part:
    //   --- start of '<relPath>', part XXXX of YYYY ---
    //   ```lang        (optional)
    //   <content-slice>
    //   ```            (optional)
    //   --- end of '<relPath>', part XXXX ---
    //
    // Because header sizes vary by part number width, we do a two-pass approach:
    // first figure out total parts with a conservative estimate, then write.

    // Compute the content bytes
    var contentBytes = Encoding.UTF8.GetBytes(content);
    var fenceOpen = lang.Length > 0 ? $"```{lang}\n" : string.Empty;
    var fenceClose = lang.Length > 0 ? "```\n" : string.Empty;

    // Overhead per part (approximate — part numbers ≤ 4 digits for the estimate)
    // "--- start of 'X', part 0001 of 0001 ---\n" + fenceOpen + fenceClose + "--- end of X, part 0001 ---\n\n"
    int overheadPerPart = Encoding.UTF8.GetByteCount(
        $"--- start of '{relPath}', part 0001 of 0001 ---\n" +
        fenceOpen + fenceClose +
        $"--- end of '{relPath}', part 0001 ---\n\n");

    // Determine how many bytes of content fit per slice (considering current md position)
    // We'll do this dynamically as we write.

    int totalParts;
    {
        // Conservative estimate: all slices get the full page minus overhead
        int usable = maxMdBytes - overheadPerPart;
        if (usable <= 0) usable = 1; // pathological: overhead alone exceeds limit
        totalParts = (contentBytes.Length + usable - 1) / usable;
        if (totalParts == 0) totalParts = 1;
    }

    int partIndex = 1;
    int contentOffset = 0;

    while (contentOffset <= contentBytes.Length)   // ≤ so we emit at least one part for empty files
    {
        EnsureWriter();

        var startTag = $"--- start of '{relPath}', part {partIndex:D4} of {totalParts:D4} ---\n";
        var endTag = $"--- end of '{relPath}', part {partIndex:D4} ---\n\n";

        int headerBytes = Encoding.UTF8.GetByteCount(startTag + fenceOpen);
        int footerBytes = Encoding.UTF8.GetByteCount(fenceClose + endTag);
        int available = maxMdBytes - currentSize - headerBytes - footerBytes;

        // If there is no room even for the headers, roll to a new md
        if (available <= 0)
        {
            writer = OpenNextMd();
            available = maxMdBytes - headerBytes - footerBytes;
        }

        int remaining = contentBytes.Length - contentOffset;
        int take = Math.Min(available, remaining);
        if (take < 0) take = 0;

        var slice = Encoding.UTF8.GetString(contentBytes, contentOffset, take);

        // Emit the block as a single write (so the md limit splits across files, not mid-tag)
        var block = new StringBuilder();
        block.Append(startTag);
        block.Append(fenceOpen);
        block.Append(slice);
        if (lang.Length > 0 && slice.Length > 0 && slice[^1] != '\n') block.Append('\n');
        block.Append(fenceClose);
        block.Append(endTag);

        WriteChunk(block.ToString());

        contentOffset += take;
        partIndex++;

        if (take == 0 || contentOffset >= contentBytes.Length) break;
    }
}

writer?.Flush();
writer?.Dispose();
Console.WriteLine($"[INFO] Done. {mdIndex - 1} .md file(s) written to '{outputDir}'.");
return 0;
