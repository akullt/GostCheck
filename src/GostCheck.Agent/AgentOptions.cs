namespace GostCheck.Agent;

/// <summary>Параметры запуска переносимого агента.</summary>
public sealed class AgentOptions
{
    public const int DefaultPort = 17890;
    public static readonly TimeSpan DefaultIdleTimeout = TimeSpan.FromMinutes(30);

    public int Port { get; init; } = DefaultPort;
    public TimeSpan IdleTimeout { get; init; } = DefaultIdleTimeout;

    /// <summary>
    /// Источники, которым разрешено обращаться к API. По умолчанию — боевой сайт
    /// и локальный домен Open Server Panel.
    /// </summary>
    public IReadOnlySet<string> AllowedOrigins { get; init; } = DefaultOrigins();

    /// <summary>Разрешить Origin: null (страница, открытая через file://).</summary>
    public bool AllowFileOrigin { get; init; }

    public bool ShowHelp { get; init; }
    public bool ShowVersion { get; init; }

    public static HashSet<string> DefaultOrigins() => new(StringComparer.Ordinal)
    {
        "https://october-art.ru",
        "https://www.october-art.ru",
        // Локальный сайт Open Server Panel доступен и по HTTP, и по HTTPS.
        "http://october-art.local",
        "http://www.october-art.local",
        "https://october-art.local",
        "https://www.october-art.local",
        // Запасные локальные адреса на случай, если домен .local заблокирован.
        "http://127.0.0.1",
        "https://127.0.0.1",
        "http://localhost",
        "https://localhost",
    };

    public static AgentOptions Parse(string[] args)
    {
        int port = DefaultPort;
        var idle = DefaultIdleTimeout;
        var origins = DefaultOrigins();
        bool allowFile = false;
        bool help = false;
        bool version = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            switch (arg)
            {
                case "--port":
                    if (++i >= args.Length || !int.TryParse(args[i], out port) || port is < 1 or > 65535)
                        throw new ArgumentException("--port требует число от 1 до 65535");
                    break;

                case "--idle-timeout":
                    if (++i >= args.Length || !int.TryParse(args[i], out int minutes) || minutes < 0)
                        throw new ArgumentException("--idle-timeout требует число минут (0 — без таймаута)");
                    idle = TimeSpan.FromMinutes(minutes);
                    break;

                case "--origin":
                    if (++i >= args.Length || string.IsNullOrWhiteSpace(args[i]))
                        throw new ArgumentException("--origin требует адрес источника, например https://october-art.ru");
                    origins.Add(args[i].TrimEnd('/'));
                    break;

                case "--allow-file":
                    allowFile = true;
                    break;

                case "--help":
                case "-h":
                    help = true;
                    break;

                case "--version":
                    version = true;
                    break;

                default:
                    throw new ArgumentException("Неизвестный параметр: " + arg);
            }
        }

        return new AgentOptions
        {
            Port = port,
            IdleTimeout = idle,
            AllowedOrigins = origins,
            AllowFileOrigin = allowFile,
            ShowHelp = help,
            ShowVersion = version,
        };
    }

    public static void PrintHelp()
    {
        Console.WriteLine("""
            GostCheck Agent 1.1 — переносимый локальный агент для веб-диагностики.

            Запуск:
              GostCheck.Agent.exe [параметры]

            Параметры:
              --port <число>          порт на 127.0.0.1 (по умолчанию 17890)
              --idle-timeout <мин>    завершение после простоя (по умолчанию 30, 0 — выкл.)
              --origin <url>          дополнительный разрешённый источник страницы
              --allow-file            разрешить страницу, открытую через file://
              --version               показать версию
              --help                  показать эту справку

            Агент не устанавливается в ОС, не создаёт служб и автозапуска,
            не пишет файлы и завершается по кнопке «Закрыть» на странице,
            при закрытии консольного окна или по таймауту простоя.
            """);
    }
}
