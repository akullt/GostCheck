using System.Net;
using System.Text.Json;
using GostCheck.Diagnostics;

namespace GostCheck.Agent;

/// <summary>HTTP-сервер агента на loopback-интерфейсе.</summary>
public static class AgentServer
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly IReadOnlyList<ICheck> Catalog = CheckCatalog.CreateAll();
    private static readonly IReadOnlyDictionary<int, ICheck> CatalogByNumber =
        Catalog.ToDictionary(c => c.Number);

    public static WebApplication Build(AgentOptions options, AgentState state)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = Array.Empty<string>(),
            ContentRootPath = AppContext.BaseDirectory,
        });

        // Агент не пишет журналы в файлы: только консоль запустившего пользователя.
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{options.Port}");
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            kestrel.AddServerHeader = false;
            kestrel.Limits.MaxRequestBodySize = 64 * 1024;
        });
        builder.Services.ConfigureHttpJsonOptions(json =>
        {
            json.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            json.SerializerOptions.DefaultIgnoreCondition =
                System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
        });

        var app = builder.Build();
        app.Use(async (context, next) =>
        {
            state.Touch();

            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";

            string origin = context.Request.Headers.Origin.ToString();
            bool hasOrigin = !string.IsNullOrEmpty(origin);
            bool originAllowed = !hasOrigin ||
                options.AllowedOrigins.Contains(origin) ||
                (options.AllowFileOrigin && origin == "null");

            if (hasOrigin && !originAllowed &&
                (HttpMethods.IsOptions(context.Request.Method) || IsStateChanging(context.Request.Method)))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                LogRequest(context, origin);
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "Источник страницы не разрешён агентом",
                    origin,
                }, JsonOptions);
                return;
            }

            if (hasOrigin && originAllowed)
            {
                context.Response.Headers["Access-Control-Allow-Origin"] = origin;
                context.Response.Headers["Vary"] = "Origin";

                // Отдаём PNA-разрешение и на предзапрос, и на сам ответ: разные
                // сборки Chromium/Яндекс Браузера проверяют его по-разному.
                // Без этого браузер может заблокировать loopback-запрос.
                context.Response.Headers["Access-Control-Allow-Private-Network"] = "true";

                if (HttpMethods.IsOptions(context.Request.Method))
                {
                    context.Response.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
                    context.Response.Headers["Access-Control-Allow-Headers"] =
                        "Content-Type, X-Request-Token";
                    context.Response.Headers["Access-Control-Max-Age"] = "600";
                    context.Response.StatusCode = StatusCodes.Status204NoContent;
                    LogRequest(context, origin);
                    return;
                }
            }

            try
            {
                await next();
                LogRequest(context, origin);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[{DateTime.Now:HH:mm:ss}] Ошибка API: {ex}");
                if (!context.Response.HasStarted)
                {
                    context.Response.Clear();
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    await context.Response.WriteAsJsonAsync(new
                    {
                        error = "Внутренняя ошибка агента",
                        detail = ex.GetType().Name + ": " + ex.Message,
                    }, JsonOptions);
                }
            }
        });

        app.MapGet("/", () => Results.Text(
            "GostCheck Agent 1.1. Локальный агент веб-диагностики. " +
            "API: /api/status, /api/checks, /api/checks/run.",
            "text/plain; charset=utf-8"));

        app.MapGet("/api/status", (HttpContext context) =>
        {
            var dto = new
            {
                status = "ok",
                name = "GostCheck.Agent",
                version = AgentInfo.Version,
                api = 1,
                pid = Environment.ProcessId,
                port = options.Port,
                checks = Catalog.Count,
                groups = new { browser = 3, agent = 11 },
                token = state.Token,
                allowedOrigins = options.AllowedOrigins.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
                allowFileOrigin = options.AllowFileOrigin,
            };
            return Json(dto);
        });

        app.MapGet("/api/checks", () => Json(Catalog
            .OrderBy(c => c.Number)
            .Select(c => new
            {
                number = c.Number,
                name = c.DisplayName,
                group = CheckGroup(c.Number),
            })
            .ToArray()));

        app.MapPost("/api/checks/run", (HttpContext context) =>
        {
            var denied = RequireToken(context, state);
            if (denied != null) return denied;

            var (run, activeRunId) = state.TryStartRun();
            if (run == null)
            {
                return Json(new
                {
                    error = "Прогон уже выполняется",
                    runId = activeRunId,
                }, StatusCodes.Status409Conflict);
            }

            _ = Task.Run(() => state.ExecuteRunAsync(run));
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Запущен прогон {run.Id}");
            return Json(new { runId = run.Id, status = "started" }, StatusCodes.Status202Accepted);
        });

        app.MapGet("/api/checks/{runId}/progress", (HttpContext context, string runId) =>
        {
            var denied = RequireToken(context, state);
            if (denied != null) return denied;

            var run = state.FindRun(runId);
            if (run == null) return Json(new { error = "Прогон не найден" }, StatusCodes.Status404NotFound);

            return Json(new
            {
                runId = run.Id,
                completed = run.Completed,
                total = Catalog.Count,
                startedAt = run.StartedAt,
                finishedAt = run.FinishedAt,
                error = run.Error,
                items = SnapshotResults(run),
            });
        });

        app.MapGet("/api/checks/{runId}/results", (HttpContext context, string runId) =>
        {
            var denied = RequireToken(context, state);
            if (denied != null) return denied;

            var run = state.FindRun(runId);
            if (run == null) return Json(new { error = "Прогон не найден" }, StatusCodes.Status404NotFound);

            var items = SnapshotResults(run);
            int success = items.Count(x => x.Status == "Success");
            int fail = items.Count(x => x.Status == "Fail");
            int skipped = items.Count(x => x.Status == "Skipped");

            string? verdict = !run.Completed
                ? null
                : success == Catalog.Count
                    ? "АРМ ГОТОВА К РАБОТЕ"
                    : "АРМ НЕ ГОТОВА К РАБОТЕ";

            return Json(new
            {
                runId = run.Id,
                completed = run.Completed,
                total = Catalog.Count,
                startedAt = run.StartedAt,
                finishedAt = run.FinishedAt,
                error = run.Error,
                success,
                fail,
                skipped,
                verdict,
                items,
            });
        });

        app.MapPost("/api/proxy", async (HttpContext context) =>
        {
            var denied = RequireToken(context, state);
            if (denied != null) return denied;

            ProxyRequest? request;
            try
            {
                request = await context.Request.ReadFromJsonAsync<ProxyRequest>();
            }
            catch (JsonException)
            {
                return Json(new { error = "Некорректный JSON" }, StatusCodes.Status400BadRequest);
            }

            if (request == null)
                return Json(new { error = "Пустой запрос" }, StatusCodes.Status400BadRequest);

            string host = (request.Host ?? string.Empty).Trim();
            int proxyPort = request.Port ?? 8080;
            if (proxyPort is < 1 or > 65535)
                return Json(new { error = "Порт прокси должен быть от 1 до 65535" },
                    StatusCodes.Status400BadRequest);

            state.Proxy.Clear();
            state.Proxy.Host = host;
            state.Proxy.Port = proxyPort;
            state.Proxy.User = request.User ?? string.Empty;
            state.Proxy.Password = request.Password ?? string.Empty;
            state.Proxy.Enabled = !string.IsNullOrWhiteSpace(host);

            return Json(new
            {
                ok = true,
                configured = state.Proxy.IsConfigured,
                host = state.Proxy.Host,
                port = state.Proxy.Port,
            });
        });

        app.MapPost("/api/session/clear", (HttpContext context) =>
        {
            var denied = RequireToken(context, state);
            if (denied != null) return denied;

            state.ClearSession();
            return Json(new { ok = true });
        });

        app.MapPost("/api/shutdown", (HttpContext context, IHostApplicationLifetime lifetime) =>
        {
            var denied = RequireToken(context, state);
            if (denied != null) return denied;

            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Получена команда завершения.");
            _ = Task.Run(async () =>
            {
                await Task.Delay(200);
                lifetime.StopApplication();
            });
            return Json(new { ok = true });
        });

        app.Lifetime.ApplicationStarted.Register(() =>
        {
            StartIdleWatcher(options, state, app.Lifetime);
        });

        return app;
    }

    public static async Task RunAsync(AgentOptions options, AgentState state)
    {
        var app = Build(options, state);

        Console.WriteLine();
        Console.WriteLine("==============================================================");
        Console.WriteLine("  GostCheck Agent 1.1 — локальный агент веб-диагностики");
        Console.WriteLine("==============================================================");
        Console.WriteLine($"  Адрес:        http://127.0.0.1:{options.Port}");
        Console.WriteLine($"  Источники:    {string.Join(", ", options.AllowedOrigins.OrderBy(x => x))}");
        if (options.AllowFileOrigin) Console.WriteLine("  Дополнительно: file:// (Origin: null)");
        Console.WriteLine($"  Простой:      {(options.IdleTimeout > TimeSpan.Zero ? options.IdleTimeout.TotalMinutes + " мин" : "без таймаута")}");
        Console.WriteLine();
        Console.WriteLine("  Агент не установлен в систему и не пишет файлы.");
        Console.WriteLine("  Не закрывайте это окно во время диагностики.");
        Console.WriteLine("  Завершение: кнопка «Закрыть» на сайте, закрытие окна или таймаут.");
        Console.WriteLine("==============================================================");
        Console.WriteLine();

        await app.RunAsync();
    }

    private static void LogRequest(HttpContext context, string origin)
    {
        // Журнал только в консоль запустившего пользователя. Origin виден, чтобы
        // сразу отличать проблему CORS от незапущенного агента.
        Console.WriteLine(
            $"[{DateTime.Now:HH:mm:ss}] {context.Request.Method} {context.Request.Path} " +
            $"Origin={(string.IsNullOrEmpty(origin) ? "-" : origin)} -> {context.Response.StatusCode}");
    }

    private static IResult? RequireToken(HttpContext context, AgentState state)
    {
        string token = context.Request.Headers["X-Request-Token"].ToString();
        if (state.IsTokenValid(token)) return null;

        return Json(new { error = "Неверный или отсутствующий токен запроса" },
            StatusCodes.Status403Forbidden);
    }

    private static bool IsStateChanging(string method) =>
        HttpMethods.IsPost(method) || HttpMethods.IsPut(method) ||
        HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method);

    private static string CheckGroup(int number) => number is 1 or 10 or 11 ? "A" : "B";

    /// <summary>
    /// Снимок результатов: ConcurrentDictionary нельзя обходить LINQ, пока
    /// CheckRunner дописывает результаты — OrderBy/Select могут упасть.
    /// </summary>
    private static ResultDto[] SnapshotResults(RunState run) =>
        run.Results
            .ToArray()
            .OrderBy(x => x.Key)
            .Select(x => ToDto(x.Key, x.Value))
            .ToArray();

    private static ResultDto ToDto(int number, CheckResult result)
    {
        CatalogByNumber.TryGetValue(number, out var check);
        return new ResultDto(
            number,
            check?.DisplayName ?? ("Проверка " + number),
            result.Status.ToString(),
            result.Message,
            (long)result.Duration.TotalMilliseconds,
            "agent",
            result.Details);
    }

    private sealed record ResultDto(
        int Number,
        string Name,
        string Status,
        string Message,
        long DurationMs,
        string Source,
        IReadOnlyDictionary<string, string> Details);

    private static IResult Json(object value, int statusCode = StatusCodes.Status200OK) =>
        Results.Json(value, JsonOptions, statusCode: statusCode);

    private static void StartIdleWatcher(AgentOptions options, AgentState state,
        IHostApplicationLifetime lifetime)
    {
        if (options.IdleTimeout <= TimeSpan.Zero) return;

        _ = Task.Run(async () =>
        {
            while (!lifetime.ApplicationStopping.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(15), lifetime.ApplicationStopping);
                }
                catch (OperationCanceledException)
                {
                    return;
                }

                if (DateTimeOffset.UtcNow - state.LastRequestUtc <= options.IdleTimeout) continue;

                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Простой дольше " +
                                  $"{options.IdleTimeout.TotalMinutes:0} мин — агент завершается.");
                lifetime.StopApplication();
                return;
            }
        });
    }

    private sealed record ProxyRequest(string? Host, int? Port, string? User, string? Password);
}

public static class AgentInfo
{
    public const string Version = "1.1";
}
