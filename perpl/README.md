# ScanToMarkdown

A C# / .NET 10 console application for recursively scanning directories, filtering files by extensions/patterns, and consolidating their contents into sequential Markdown files (`001.md`, `002.md`, `003.md`, ...), while respecting a maximum size limit per file.

## Features

- Recursive scanning of the specified directory.
- Filtering by extensions and `*` patterns.
- Generation of multiple sequential `.md` files.
- Splitting a single input file across multiple `.md` files.
- Honors the configurable limit in `appsettings.json`.
- Language detection for fenced code blocks when the extension is known.
- Preservation of UTF-8 boundaries when splitting content.
- Exact header/footer overhead calculation with convergence based on the real total number of parts.

## Command line

```bash
ScanToMarkdown <input-path> <extensions> [output-path]
```

### Parameters

1. `input-path`
   - base path to be scanned recursively.
   - examples: `./`, `.\\`, `\\temp`

2. `extensions`
   - list separated by `,` or `;`.
   - examples: `.cs,.h,.cpp,.*cpp*`

3. `output-path`
   - optional.
   - if omitted, the `.md` files will be generated in the directory where the program was invoked.

## Examples

```bash
ScanToMarkdown .\\ ".cs,.h,.cpp,.*cpp*"
ScanToMarkdown ./ ".cs;.json;.xml" ./output
```

## appsettings.json

```json
{
  "ScanToMarkdown": {
    "MaxMarkdownSizeBytes": 28672
  }
}
```

## Generated output

Example of a block in one of the `.md` files:

```text
--- start of 'src/FolderA/FolderB/File.java', part 0001 of 0003 ---
```java
...
```
--- end of 'src/FolderA/FolderB/File.java', part 0001 ---
```

Generated files:

```text
001.md
002.md
003.md
```

## Project structure

```text
ScanToMarkdown/
  Core/
    Application.cs
  Models/
    AppSettings.cs
    CommandLineOptions.cs
    CommandLineParserParameters.cs
    FileChunk.cs
    FileMatcherParameters.cs
    FileScannerParameters.cs
    MarkdownBatchWriterParameters.cs
    MarkdownDocumentState.cs
    PathResolverParameters.cs
  Services/
    CommandLineParser.cs
    ContentChunker.cs
    FileMatcher.cs
    FileScanner.cs
    MarkdownBatchWriter.cs
    MarkdownBlockFactory.cs
    MarkdownLanguageMap.cs
    PathResolver.cs
    UsagePrinter.cs
  Program.cs
  ScanToMarkdown.csproj
  appsettings.json
```

## Notes

- The project was structured into small classes with single responsibilities.
- Methods with multiple parameters use dedicated parameter classes.
- The input directory is the base for the relative path displayed in the Markdown blocks.
- The default output directory is the current working directory from which the process was invoked.
