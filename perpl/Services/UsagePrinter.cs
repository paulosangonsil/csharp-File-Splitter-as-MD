namespace ScanToMarkdown.Services;

internal static class UsagePrinter
{
    public static void Print()
    {
        Console.WriteLine("Uso:");
        Console.WriteLine("  ScanToMarkdown <caminho-entrada> <extensoes> [caminho-saida] [start-from]");
        Console.WriteLine();
        Console.WriteLine("Exemplos:");
        Console.WriteLine("  ScanToMarkdown .\\ \".cs,.h,.cpp,.*cpp*\"");
        Console.WriteLine("  ScanToMarkdown ./ \".cs;.csproj;.json\" ./saida");
        Console.WriteLine("  ScanToMarkdown ./ \".cs;.csproj;.json\" 5");
        Console.WriteLine("  ScanToMarkdown ./ \".cs;.csproj;.json\" ./saida 5");
    }
}
