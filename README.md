# C# File Splitter as Markdown

A solution with multiple implementations of a file scanning and splitting utility that converts source code files into Markdown format, dividing them into manageable chunks based on a configurable size limit.

## Overview

This solution contains **4 different implementations** of the same concept, each with a different approach or architecture:

1. **Gemini** - `gemini/ScannerApp.csproj`
2. **Deepseek** - `deepseek/FileToMarkdown/FileToMarkdown.csproj`
3. **Perplexity** - `perpl/ScanToMarkdown.csproj`
4. **Claude** - `claude/CodeDumper.csproj`

Each implementation scans source code files from a directory tree, applies language-specific syntax highlighting to Markdown code fences, and splits large files across multiple `.md` files to respect a configurable byte limit.

---

## Projects

### 1. Gemini - ScannerApp

**Location:** `gemini/`  
**Assembly:** `ScannerApp.exe`

A straightforward, procedural implementation with inline logic. Uses regex patterns to match file extensions and handles UTF-8 boundary detection to avoid splitting multibyte characters.

**Key Features:**
- Regex-based extension filtering (supports wildcards like `.*cpp*`)
- Manual UTF-8 boundary adjustment
- Configurable max Markdown file size (default: 28 KB)
- Reads config from `appsettings.json`

**Usage:**
```bash
ScannerApp.exe <scan_path> <extensions> [output_path]
ScannerApp.exe .\ ".cs, .h, .cpp" .\output
```

---

### 2. Deepseek - FileToMarkdown

**Location:** `deepseek/FileToMarkdown/`  
**Assembly:** `FileToMarkdown.exe`

A balanced implementation with helper functions for overhead calculation and simulation of file splits. Uses glob-like pattern matching.

**Key Features:**
- Simulates content splitting to calculate exact part numbers before writing
- Byte-level overhead calculation for headers/footers
- Careful UTF-8 boundary handling with multipart scenarios
- Language identifier mapping for syntax highlighting

**Usage:**
```bash
FileToMarkdown.exe <scan_path> <extensions> [output_path]
FileToMarkdown.exe .\ "*.cs,*.cpp,*cpp*" .\output
```

---

### 3. Perplexity - ScanToMarkdown

**Location:** `perpl/`  
**Assembly:** `ScanToMarkdown.exe`

A fully modular, service-based architecture with separate concerns: command-line parsing, path resolution, file discovery, and content writing. Uses dependency injection patterns.

**Key Components:**
- `Core/Application.cs` - Main orchestration logic
- `Services/` - Specialized service classes (path resolution, file operations)
- `Models/` - Data models and configuration classes
- Comprehensive error handling and validation

**Key Features:**
- Structured command-line parsing with validation
- Separate `InputDirectory` and `OutputDirectory` resolution
- Service-oriented architecture
- Configuration via `appsettings.json` with Binder support
- Language identifier mapping

**Usage:**
```bash
ScanToMarkdown.exe <input_path> <extensions> [output_path]
```

---

### 4. Claude - CodeDumper

**Location:** `claude/`  
**Assembly:** `CodeDumper.exe`

A well-organized implementation with clear separation between argument parsing, configuration, extension matching, and file writing. Includes detailed comments and uses modern C# features.

**Key Features:**
- Verbose error messages with context
- Glob pattern matching without external dependencies
- Clear section comments for logical organization
- Supports wildcard extensions (e.g., `.*cpp*`)
- Configurable markdown file size limit

**Usage:**
```bash
CodeDumper.exe <scan-path> <ext1[,ext2,...]> [output-path]
CodeDumper.exe ./src .cs,.h,.cpp ./out
CodeDumper.exe C:\project .*cpp*
```

---

## Common Features

All implementations share these core features:

- **Recursive file scanning** across directory trees
- **Flexible extension filtering** with wildcard support
- **UTF-8 aware splitting** to preserve character integrity
- **Markdown formatting** with language-specific syntax highlighting
- **Configurable file size limits** (default ~28 KB)
- **Part numbering** with format: `part XXXX of XXXX`
- **Configuration via JSON** (`appsettings.json`)

### Output Format

Each file is wrapped with delimiters and a code fence:

```
--- start of 'relative/path/file.cs', part 0001 of 0003 ---
```csharp
// File content here...
// (split across multiple .md files if needed)
```
--- end of 'relative/path/file.cs', part 0001 ---
```

---

## Building and Running

### Prerequisites
- .NET 10 SDK

### Build All Projects
```bash
dotnet build
```

### Build Specific Project
```bash
dotnet build gemini/ScannerApp.csproj
dotnet build deepseek/FileToMarkdown/FileToMarkdown.csproj
dotnet build perpl/ScanToMarkdown.csproj
dotnet build claude/CodeDumper.csproj
```

### Run Examples

**Scan C# files:**
```bash
ScannerApp.exe . ".cs" ./output
FileToMarkdown.exe . "*.cs" ./output
ScanToMarkdown.exe . "*.cs" ./output
CodeDumper.exe . ".cs" ./output
```

**Scan multiple extensions:**
```bash
ScannerApp.exe . ".cs, .h, .cpp" ./output
FileToMarkdown.exe . "*.cs,*.h,*.cpp" ./output
CodeDumper.exe . ".cs,.h,.cpp" ./output
```

**With wildcards:**
```bash
ScannerApp.exe . ".*cpp*" ./output
CodeDumper.exe . ".*cpp*" ./output
```

---

## Configuration

Each project can be configured via an optional `appsettings.json` file placed next to the executable:

### Gemini (ScannerApp)
```json
{
  "MaxMdSizeInBytes": 28672
}
```

### Deepseek (FileToMarkdown)
```json
{
  "MaxMdFileSizeKB": 28
}
```

### Perplexity (ScanToMarkdown)
```json
{
  "ScanToMarkdown": {
	"MaxMarkdownSizeBytes": 28672
  }
}
```

### Claude (CodeDumper)
```json
{
  "MaxMdSizeBytes": 28672
}
```

---

## Comparison

| Feature | Gemini | Deepseek | Perplexity | Claude |
|---------|--------|----------|------------|--------|
| **Architecture** | Procedural | Functional | Service-based | Modular |
| **Code Organization** | Single file | Single file | Multi-file/services | Single file |
| **Error Handling** | Basic | Basic | Comprehensive | Detailed |
| **Configuration** | Simple JSON | Simple JSON | Advanced (Binder) | Simple JSON |
| **Extensibility** | Low | Low | High | Medium |
| **Size Calculation** | Direct | Simulated | Simulated | Direct |

---

## Language Identifier Support

All implementations support syntax highlighting for common languages:

- C/C++: `.c`, `.cpp`, `.h`, `.hpp`, `.cc`, `.cxx`
- C#: `.cs`
- Java: `.java`
- Python: `.py`
- JavaScript: `.js`
- TypeScript: `.ts`
- HTML: `.html`, `.htm`
- CSS: `.css`
- JSON: `.json`
- XML: `.xml`, `.csproj`
- Bash/Shell: `.sh`, `.bash`
- PowerShell: `.ps1`
- Markdown: `.md`

---

## Exit Codes

### Gemini (ScannerApp)
- `0` - Success
- Implicit error with message output

### Deepseek (FileToMarkdown)
- `0` - Success
- `1` - Invalid arguments or errors

### Perplexity (ScanToMarkdown)
- `0` - Success
- `1` - Configuration or argument error
- `2` - File system or processing error

### Claude (CodeDumper)
- `0` - Success
- `1` - Invalid arguments
- `2` - Scan path not found or file system error

---

## Notes

- All projects target **.NET 10**
- All implementations handle **UTF-8 encoding** correctly
- All respect **byte limits** while maintaining character integrity
- **Extension patterns** support wildcards (e.g., `.*cpp*`)
- **Large files** are automatically split across multiple markdown files

---

## License

This is a demonstration project showing multiple implementation approaches for the same problem.
