using System.Text;
using ScanToMarkdown.Models;

namespace ScanToMarkdown.Services;

internal sealed class ContentChunker
{
    private readonly Encoding _encoding;

    public ContentChunker()
    {
        _encoding = new UTF8Encoding(false);
    }

    public IReadOnlyList<FileChunk> Split(string displayPath, string? languageTag, byte[] fileBytes, int maxMarkdownSizeBytes)
    {
        if (fileBytes.Length == 0)
        {
            return
            [
                new FileChunk
                {
                    Content = string.Empty,
                    PartNumber = 1,
                    TotalParts = 1
                }
            ];
        }

        var estimatedTotalParts = 1;
        List<string> chunks;

        while (true)
        {
            chunks = SplitUsingKnownTotalParts(new SplitUsingKnownTotalPartsParameters
            {
                DisplayPath = displayPath,
                LanguageTag = languageTag,
                FileBytes = fileBytes,
                MaxMarkdownSizeBytes = maxMarkdownSizeBytes,
                TotalParts = estimatedTotalParts
            });

            if (chunks.Count == estimatedTotalParts)
            {
                break;
            }

            estimatedTotalParts = chunks.Count;
        }

        return chunks
            .Select((content, index) => new FileChunk
            {
                Content = content,
                PartNumber = index + 1,
                TotalParts = chunks.Count
            })
            .ToArray();
    }

    private List<string> SplitUsingKnownTotalParts(SplitUsingKnownTotalPartsParameters parameters)
    {
        var chunks = new List<string>();
        var offset = 0;
        var partNumber = 1;

        while (offset < parameters.FileBytes.Length)
        {
            var contentLength = FindBestContentLength(new FindBestContentLengthParameters
            {
                DisplayPath = parameters.DisplayPath,
                LanguageTag = parameters.LanguageTag,
                FileBytes = parameters.FileBytes,
                Offset = offset,
                MaxMarkdownSizeBytes = parameters.MaxMarkdownSizeBytes,
                PartNumber = partNumber,
                TotalParts = parameters.TotalParts
            });

            if (contentLength <= 0)
            {
                throw new InvalidOperationException("Não foi possível encaixar nem mesmo o menor bloco no tamanho máximo configurado. Aumente 'MaxMarkdownSizeBytes'.");
            }

            chunks.Add(_encoding.GetString(parameters.FileBytes, offset, contentLength));
            offset += contentLength;
            partNumber++;
        }

        return chunks;
    }

    private int FindBestContentLength(FindBestContentLengthParameters parameters)
    {
        var availableBytes = parameters.MaxMarkdownSizeBytes;
        var remainingBytes = parameters.FileBytes.Length - parameters.Offset;
        var low = 1;
        var high = remainingBytes;
        var best = 0;

        while (low <= high)
        {
            var candidate = low + ((high - low) / 2);
            candidate = AdjustToUtf8Boundary(parameters.FileBytes, parameters.Offset, candidate);
            if (candidate <= 0)
            {
                high = low - 1;
                continue;
            }

            var content = _encoding.GetString(parameters.FileBytes, parameters.Offset, candidate);
            var block = MarkdownBlockFactory.Create(parameters.DisplayPath, parameters.LanguageTag, content, parameters.PartNumber, parameters.TotalParts);
            var blockBytes = _encoding.GetByteCount(block);

            if (blockBytes <= availableBytes)
            {
                best = candidate;
                low = candidate + 1;
            }
            else
            {
                high = candidate - 1;
            }
        }

        if (best > 0)
        {
            return AdjustToUtf8Boundary(parameters.FileBytes, parameters.Offset, best);
        }

        return 0;
    }

    private static int AdjustToUtf8Boundary(byte[] bytes, int offset, int count)
    {
        var candidate = Math.Min(count, bytes.Length - offset);
        while (candidate > 0 && offset + candidate < bytes.Length)
        {
            var nextByte = bytes[offset + candidate];
            if ((nextByte & 0b1100_0000) != 0b1000_0000)
            {
                break;
            }

            candidate--;
        }

        return candidate;
    }

    private sealed class SplitUsingKnownTotalPartsParameters
    {
        public required string DisplayPath { get; init; }
        public required string? LanguageTag { get; init; }
        public required byte[] FileBytes { get; init; }
        public required int MaxMarkdownSizeBytes { get; init; }
        public required int TotalParts { get; init; }
    }

    private sealed class FindBestContentLengthParameters
    {
        public required string DisplayPath { get; init; }
        public required string? LanguageTag { get; init; }
        public required byte[] FileBytes { get; init; }
        public required int Offset { get; init; }
        public required int MaxMarkdownSizeBytes { get; init; }
        public required int PartNumber { get; init; }
        public required int TotalParts { get; init; }
    }
}
