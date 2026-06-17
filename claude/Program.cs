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
        Usage: CodeDumper <scan-path> <ext1[,ext2,...]> [output-path] [start-index] [prefix]

        Examples:
          CodeDumper ./src .cs,.h,.cpp ./out
          CodeDumper ./src .cs,.h,.cpp ./out 5          <- começa em 005.md
          CodeDumper ./src .cs,.h,.cpp ./out 10 pcl_impl <- gera pcl_impl-010.md, pcl_impl-011.md, ...
          CodeDumper C:\project .*cpp*
        """);
    return 1;
}

string scanPath = Path.GetFullPath(args[0]);
string[] rawExts = args[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
string outputDir = args.Length >= 3 ? Path.GetFullPath(args[2]) : invocationDir;

// Parâmetros opcionais: start-index e prefix podem vir em qualquer ordem após outputDir.
// Regra: se o token for um inteiro ≥ 1, é o start-index; caso contrário, é o prefixo.
int mdStartIndex = 1;
string mdPrefix = string.Empty;

for (int i = 3; i < args.Length; i++)
{
    if (int.TryParse(args[i], out int parsedStart) && parsedStart >= 1)
        mdStartIndex = parsedStart;
    else
        mdPrefix = args[i];
}

if (!Directory.Exists(scanPath))
{
    Console.Error.WriteLine($"[ERROR] Scan path not found: {scanPath}");
    return 2;
}

Directory.CreateDirectory(outputDir);

// ─── Extension matching ───────────────────────────────────────────────────────

bool MatchesAnyExtension(string filePath)
{
    var ext = Path.GetExtension(filePath);
    var filename = Path.GetFileName(filePath);

    foreach (var pattern in rawExts)
    {
        var p = pattern.StartsWith('.') ? pattern : '.' + pattern;

        if (p.Contains('*') || p.Contains('?'))
        {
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
        _ => string.Empty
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

Console.WriteLine($"[INFO] Found {files.Count} file(s). Max .md size: {maxMdBytes} bytes. Starting index: {mdStartIndex:D3}. Prefix: '{(mdPrefix.Length > 0 ? mdPrefix : "(none)")}'.");

// ─── Writer state ─────────────────────────────────────────────────────────────

int mdIndex = mdStartIndex;
int currentSize = 0;
StreamWriter? writer = null;

// Gera o nome do arquivo .md com base no prefixo e índice.
// Com prefixo  → "pcl_impl-010.md"
// Sem prefixo  → "010.md"
string MdFileName(int index) =>
    mdPrefix.Length > 0
        ? $"{mdPrefix}-{index:D3}.md"
        : $"{index:D3}.md";

StreamWriter OpenNextMd()
{
    writer?.Flush();
    writer?.Dispose();
    var path = Path.Combine(outputDir, MdFileName(mdIndex));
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

// ─── Write helper ─────────────────────────────────────────────────────────────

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

    var contentBytes = Encoding.UTF8.GetBytes(content);
    var fenceOpen = lang.Length > 0 ? $"```{lang}\n" : string.Empty;
    var fenceClose = lang.Length > 0 ? "```\n" : string.Empty;

    int overheadPerPart = Encoding.UTF8.GetByteCount(
        $"--- start of '{relPath}', part 0001 of 0001 ---\n" +
        fenceOpen + fenceClose +
        $"--- end of '{relPath}', part 0001 ---\n\n");

    int totalParts;
    {
        int usable = maxMdBytes - overheadPerPart;
        if (usable <= 0) usable = 1;
        totalParts = (contentBytes.Length + usable - 1) / usable;
        if (totalParts == 0) totalParts = 1;
    }

    int partIndex = 1;
    int contentOffset = 0;

    while (contentOffset <= contentBytes.Length)
    {
        EnsureWriter();

        var startTag = $"--- start of '{relPath}', part {partIndex:D4} of {totalParts:D4} ---\n";
        var endTag = $"--- end of '{relPath}', part {partIndex:D4} ---\n\n";

        int headerBytes = Encoding.UTF8.GetByteCount(startTag + fenceOpen);
        int footerBytes = Encoding.UTF8.GetByteCount(fenceClose + endTag);
        int available = maxMdBytes - currentSize - headerBytes - footerBytes;

        if (available <= 0)
        {
            writer = OpenNextMd();
            available = maxMdBytes - headerBytes - footerBytes;
        }

        int remaining = contentBytes.Length - contentOffset;
        int take = Math.Min(available, remaining);
        if (take < 0) take = 0;

        var slice = Encoding.UTF8.GetString(contentBytes, contentOffset, take);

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
