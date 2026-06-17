using Microsoft.Extensions.Configuration;
using ScanToMarkdown.Models;
using ScanToMarkdown.Services;

namespace ScanToMarkdown.Core;

internal static class Application
{
    public static async Task<int> RunAsync(string[] args)
    {
        CommandLineOptions options;

        try
        {
            options = CommandLineParser.Parse(new CommandLineParserParameters
            {
                Args = args
            });
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            UsagePrinter.Print();
            return 1;
        }

        var invocationDirectory = Directory.GetCurrentDirectory();
        var configuration = BuildConfiguration(invocationDirectory);
        var settings = configuration.GetSection(AppSettings.SectionName).Get<AppSettings>() ?? new AppSettings();

        if (settings.MaxMarkdownSizeBytes <= 0)
        {
            Console.Error.WriteLine("appsettings.json possui 'ScanToMarkdown:MaxMarkdownSizeBytes' inválido.");
            return 1;
        }

        var pathResolver = new PathResolver(new PathResolverParameters
        {
            InvocationDirectory = invocationDirectory
        });

        var inputDirectory = pathResolver.ResolveInputDirectory(options.InputPath);
        if (!Directory.Exists(inputDirectory))
        {
            Console.Error.WriteLine($"Diretório de entrada não encontrado: '{inputDirectory}'.");
            return 1;
        }

        var outputDirectory = pathResolver.ResolveOutputDirectory(options.OutputPath);
        Directory.CreateDirectory(outputDirectory);

        var fileMatcher = new FileMatcher(new FileMatcherParameters
        {
            RawPatterns = options.ExtensionPatterns
        });

        var fileScanner = new FileScanner(new FileScannerParameters
        {
            RootDirectory = inputDirectory,
            Matcher = fileMatcher
        });

        var writer = new MarkdownBatchWriter(new MarkdownBatchWriterParameters
        {
            OutputDirectory = outputDirectory,
            MaxMarkdownSizeBytes = settings.MaxMarkdownSizeBytes,
            RootInputDirectory = inputDirectory,
            StartFromSequence = options.StartFromSequence,
            FilePrefix = options.FilePrefix
        });

        await using (writer.ConfigureAwait(false))
        {
            foreach (var filePath in fileScanner.Scan())
            {
                await writer.WriteFileAsync(filePath).ConfigureAwait(false);
            }
        }

        Console.WriteLine($"Arquivos processados: {writer.ProcessedFileCount}");
        Console.WriteLine($"Arquivos .md gerados: {writer.GeneratedFileCount}");
        Console.WriteLine($"Diretório de saída: {outputDirectory}");

        return 0;
    }

    private static IConfiguration BuildConfiguration(string invocationDirectory)
    {
        return new ConfigurationBuilder()
            .SetBasePath(invocationDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .Build();
    }
}
