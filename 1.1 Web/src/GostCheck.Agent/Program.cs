using System.Runtime.InteropServices;
using System.Text;

namespace GostCheck.Agent;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.Title = "GostCheck Agent 1.1";

        AgentOptions options;
        try
        {
            options = AgentOptions.Parse(args);
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine("Ошибка: " + ex.Message);
            Console.Error.WriteLine();
            AgentOptions.PrintHelp();
            return 2;
        }

        if (options.ShowHelp)
        {
            AgentOptions.PrintHelp();
            return 0;
        }

        if (options.ShowVersion)
        {
            Console.WriteLine($"GostCheck Agent {AgentInfo.Version}");
            return 0;
        }

        var state = new AgentState(options);

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            Console.WriteLine();
            Console.WriteLine("Завершение по Ctrl+C…");
            Environment.Exit(0);
        };

        try
        {
            await AgentServer.RunAsync(options, state);
            return 0;
        }
        catch (IOException ex) when (ex.Message.Contains("address already in use",
                                       StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine($"Порт {options.Port} уже занят. " +
                                    "Закройте другой экземпляр агента или укажите --port.");
            return 3;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Не удалось запустить агент: " + ex.Message);
            return 1;
        }
    }
}
