using ScanToMarkdown.Models;

namespace ScanToMarkdown.Services;

internal static class CommandLineParser
{
    public static CommandLineOptions Parse(CommandLineParserParameters parameters)
    {
        var args = parameters.Args;
        if (args.Length < 2 || args.Length > 5)
        {
            throw new ArgumentException("Quantidade de parâmetros inválida.");
        }

        var extensionPatterns = args[1]
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToArray();

        if (extensionPatterns.Length == 0)
        {
            throw new ArgumentException("Nenhuma extensão/padrão foi informado.");
        }

        string? outputPath = null;
        string? filePrefix = null;
        var startFromSequence = 1;

        if (args.Length == 3)
        {
            // 3rd argument: outputPath or startFrom
            if (int.TryParse(args[2], out var parsed) && parsed >= 1)
                startFromSequence = parsed;
            else
                outputPath = args[2];
        }
        else if (args.Length == 4)
        {
            // 3rd is outputPath or startFrom; 4th is startFrom or filePrefix
            if (int.TryParse(args[2], out var parsedStart) && parsedStart >= 1)
            {
                // args[2] = startFrom, args[3] = filePrefix
                startFromSequence = parsedStart;
                filePrefix = args[3];
            }
            else
            {
                outputPath = args[2];

                // args[3] can be startFrom (int) or filePrefix (string)
                if (int.TryParse(args[3], out var parsedSeq) && parsedSeq >= 1)
                    startFromSequence = parsedSeq;
                else
                    filePrefix = args[3];
            }
        }
        else if (args.Length == 5)
        {
            outputPath = args[2];

            if (!int.TryParse(args[3], out var parsed) || parsed < 1)
                throw new ArgumentException("O parâmetro 'start-from' deve ser um número inteiro maior ou igual a 1.");

            startFromSequence = parsed;
            filePrefix = args[4];
        }

        return new CommandLineOptions
        {
            InputPath = args[0],
            ExtensionPatterns = extensionPatterns,
            OutputPath = outputPath,
            StartFromSequence = startFromSequence,
            FilePrefix = filePrefix
        };
    }
}
