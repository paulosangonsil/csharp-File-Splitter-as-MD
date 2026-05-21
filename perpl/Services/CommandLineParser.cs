using ScanToMarkdown.Models;

namespace ScanToMarkdown.Services;

internal static class CommandLineParser
{
    public static CommandLineOptions Parse(CommandLineParserParameters parameters)
    {
        var args = parameters.Args;
        if (args.Length < 2 || args.Length > 3)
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

        return new CommandLineOptions
        {
            InputPath = args[0],
            ExtensionPatterns = extensionPatterns,
            OutputPath = args.Length >= 3 ? args[2] : null
        };
    }
}
