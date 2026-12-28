using System;
using System.Linq;
using System.Text;
using Avalonia;

namespace Avalo;

class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.InputEncoding = Encoding.UTF8;
        }
        catch
        {
        }

        if (args.Any(a => a is "--help" or "-h"))
        {
            Console.WriteLine("Использование:");
            Console.WriteLine("  dotnet run --project Avalo.csproj     Запуск с встроенной БД SQLite (Yes.db)");
            Console.WriteLine("  ./Avalo  (или Avalo.exe)              Запуск готового файла из консоли");
            Console.WriteLine("  --init-db / --check-db                Инициализировать/проверить Yes.db и выйти");
            return;
        }

        bool ok = Database.EnsureDatabaseReady(out string dbSummary);

        Console.WriteLine("====================================================");
        Console.WriteLine(" КСК и ипподром «Аллюр» — запуск через консоль");
        Console.WriteLine("====================================================");
        Console.WriteLine($" Встроенная БД SQLite: {Database.DatabasePath}");
        Console.WriteLine($" Состояние БД:       {dbSummary}");
        Console.WriteLine("====================================================");

        if (args.Any(a => a is "--init-db" or "--check-db"))
        {
            Environment.ExitCode = ok ? 0 : 1;
            return;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
