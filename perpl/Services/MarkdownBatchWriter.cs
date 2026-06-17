using System.Text;
using ScanToMarkdown.Models;

namespace ScanToMarkdown.Services;

internal sealed class MarkdownBatchWriter : IAsyncDisposable
{
    private readonly ContentChunker _contentChunker;
    private readonly Encoding _encoding;
    private readonly int _maxMarkdownSizeBytes;
    private readonly string _outputDirectory, _rootInputDirectory;
    private readonly string? _filePrefix;
    private MarkdownDocumentState? _currentDocument;
    private int _generatedFileCount, _processedFileCount;

    public MarkdownBatchWriter(MarkdownBatchWriterParameters parameters)
    {
        _contentChunker = new ContentChunker();
        _encoding = new UTF8Encoding(false);
        _maxMarkdownSizeBytes = parameters.MaxMarkdownSizeBytes;
        _outputDirectory = parameters.OutputDirectory;
        _rootInputDirectory = parameters.RootInputDirectory;
        _filePrefix = parameters.FilePrefix;
        _generatedFileCount = parameters.StartFromSequence - 1; // próximo será StartFromSequence
    }

    public int GeneratedFileCount => _generatedFileCount;
    public int ProcessedFileCount => _processedFileCount;

    public async Task WriteFileAsync(string filePath)
    {
        var fileBytes = await File.ReadAllBytesAsync(filePath).ConfigureAwait(false);
        var relativePath = NormalizePath(Path.GetRelativePath(_rootInputDirectory, filePath));
        var languageTag = MarkdownLanguageMap.ResolveFromFilePath(filePath);
        var chunks = _contentChunker.Split(relativePath, languageTag, fileBytes, _maxMarkdownSizeBytes);

        foreach (var chunk in chunks)
        {
            var block = MarkdownBlockFactory.Create(relativePath, languageTag, chunk.Content, chunk.PartNumber, chunk.TotalParts);
            await WriteBlockAsync(block).ConfigureAwait(false);
        }

        _processedFileCount++;
    }

    private async Task WriteBlockAsync(string block)
    {
        var remainingBytes = await EnsureDocumentAndGetRemainingCapacityAsync().ConfigureAwait(false);
        var blockBytes = _encoding.GetByteCount(block);

        if (blockBytes > _maxMarkdownSizeBytes)
        {
            throw new InvalidOperationException("Um bloco excedeu o tamanho máximo permitido do markdown.");
        }

        if (blockBytes > remainingBytes)
        {
            await RotateDocumentAsync().ConfigureAwait(false);
        }

        await _currentDocument!.Writer.WriteAsync(block).ConfigureAwait(false);
        await _currentDocument.Writer.FlushAsync().ConfigureAwait(false);
    }

    private async Task<int> EnsureDocumentAndGetRemainingCapacityAsync()
    {
        if (_currentDocument is null)
        {
            _currentDocument = await OpenNextDocumentAsync().ConfigureAwait(false);
        }

        var currentLength = _currentDocument.Stream.Length;
        return (int)Math.Max(0, _maxMarkdownSizeBytes - currentLength);
    }

    private async Task RotateDocumentAsync()
    {
        if (_currentDocument is not null)
        {
            await _currentDocument.Writer.FlushAsync().ConfigureAwait(false);
            await _currentDocument.Writer.DisposeAsync().ConfigureAwait(false);
            await _currentDocument.Stream.DisposeAsync().ConfigureAwait(false);
        }

        _currentDocument = await OpenNextDocumentAsync().ConfigureAwait(false);
    }

    private Task<MarkdownDocumentState> OpenNextDocumentAsync()
    {
        var sequence = _generatedFileCount + 1;
        var sequenceStr = sequence.ToString("000");
        var fileName = _filePrefix is not null && _filePrefix.Length > 0
            ? $"{_filePrefix}-{sequenceStr}.md"
            : $"{sequenceStr}.md";
        var filePath = Path.Combine(_outputDirectory, fileName);
        var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read);
        var writer = new StreamWriter(stream, _encoding);

        _generatedFileCount = sequence;

        return Task.FromResult(new MarkdownDocumentState
        {
            Stream = stream,
            Writer = writer,
            FilePath = filePath,
            Sequence = sequence
        });
    }

    private static string NormalizePath(string path)
    {
        return path.Replace('\\', '/');
    }

    public async ValueTask DisposeAsync()
    {
        if (_currentDocument is null)
        {
            return;
        }

        await _currentDocument.Writer.FlushAsync().ConfigureAwait(false);
        await _currentDocument.Writer.DisposeAsync().ConfigureAwait(false);
        await _currentDocument.Stream.DisposeAsync().ConfigureAwait(false);
        _currentDocument = null;
    }
}
