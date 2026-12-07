using GostCheck.App.Controls;
using GostCheck.Diagnostics;

namespace GostCheck.App.Forms;

/// <summary>
/// Вкладка «Тестирование»: 14 диодов в два столбца, неблокирующий баннер
/// прокси/DLP, строка состояния и кнопки «Тест», «Печать», «Закрыть».
/// </summary>
internal sealed class TestingTab : UserControl
{
    // Диоды пронумерованы по Internal Number проверок: 1..14.
    private static readonly int[] DisplayOrder =
        { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 };

    private static readonly Dictionary<int, string> Labels = new()
    {
        [1] = "Яндекс Браузер (версия)",
        [2] = "ГОСТ в Яндекс Браузере",
        [3] = "КриптоПро CSP (наличие)",
        [4] = "КриптоПро CSP (версия)",
        [5] = "Рутокен Плагин",
        [6] = "Адаптер Рутокен: наличие",
        [13] = "Адаптер Рутокен: статус",
        [14] = "Адаптер Рутокен: версия",
        [7] = "Ключ Рутокен ЭЦП 3.0",
        [8] = "Корневые сертификаты",
        [9] = "СОС / CRL",
        [10] = "Порт 443",
        [11] = "Порт 9443",
        [12] = "TLS-ГОСТ (порт 9443)",
    };

    private readonly IReadOnlyList<ICheck> _checks;
    private readonly Dictionary<int, CheckLed> _leds = new();
    private readonly ProxySettings _proxy;
    private readonly Label _status;
    private readonly UiButton _testButton;
    private readonly UiButton _printButton;
    private readonly UiButton _closeButton;
    private readonly Panel _banner;

    private CancellationTokenSource? _cts;
    private bool _running;
    private IReadOnlyList<CheckResult>? _results;

    public TestingTab(ProxySettings proxy)
    {
        _proxy = proxy;
        _checks = CheckCatalog.CreateAll(proxy);
        Dock = DockStyle.Fill;
        BackColor = Theme.CardBackground;
        AutoScroll = false;

        _banner = BuildBanner();
        var grid = BuildGrid();
        var actions = BuildActions(out _status, out _testButton, out _printButton, out _closeButton);

        // Сначала Fill, затем Bottom и Top — так Fill получает оставшееся место.
        Controls.Add(grid);
        Controls.Add(actions);
        Controls.Add(_banner);
    }

    /// <summary>Результаты последнего прогона (для кнопки «Печать»).</summary>
    public IReadOnlyList<CheckResult>? Results => _results;

    /// <summary>Проверки в том порядке, в котором они отображаются.</summary>
    public IReadOnlyList<ICheck> Checks => _checks;

    /// <summary>Время завершения последнего прогона.</summary>
    public DateTime? LastRunAt { get; private set; }

    /// <summary>Обнаружен прокси или подмена сертификата.</summary>
    public bool ProxyDetected { get; private set; }

    /// <summary>Идёт ли сейчас прогон.</summary>
    public bool IsRunning => _running;

    public event EventHandler? PrintRequested;

    public event EventHandler? CloseRequested;

    /// <summary>Отменяет выполняющийся прогон (при закрытии окна).</summary>
    public void Cancel()
    {
        _cts?.Cancel();
    }

    private Panel BuildBanner()
    {
        var banner = new Panel
        {
            Dock = DockStyle.Top,
            Height = 48,
            BackColor = Theme.HighlightBackground,
            Padding = new Padding(12, 6, 8, 6),
            Visible = false,
        };
        banner.Paint += (_, e) =>
        {
            using var brush = new SolidBrush(Theme.Orange);
            e.Graphics.FillRectangle(brush, 0, 0, 4, banner.ClientSize.Height);
        };
        banner.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "⚠ Обнаружен корпоративный прокси-сервер или система фильтрации трафика (DLP). " +
                   "Возможна подмена сертификатов. При ошибках соединения обратитесь к системному администратору.",
            Font = Theme.Small,
            ForeColor = Theme.TextMain,
            AutoSize = false,
            UseCompatibleTextRendering = true,
        });
        return banner;
    }

    private TableLayoutPanel BuildGrid()
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 7,
            BackColor = Theme.WindowBackground,
            AutoScroll = false,
            Padding = new Padding(8),
            CellBorderStyle = TableLayoutPanelCellBorderStyle.None,
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        for (int i = 0; i < 7; i++)
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 7f));

        var byNumber = _checks.ToDictionary(c => c.Number);
        for (int i = 0; i < DisplayOrder.Length; i++)
        {
            int number = DisplayOrder[i];
            var led = new CheckLed($"{number:D2}. {Labels[number]}");
            _leds.Add(number, led);
            grid.Controls.Add(led, i / 7, i % 7);
            // Валидация соответствия номера реальной проверке.
            _ = byNumber[number];
        }
        return grid;
    }

    private Panel BuildActions(out Label status, out UiButton test, out UiButton print, out UiButton close)
    {
        var actions = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 54,
            BackColor = Theme.ButtonBarBackground,
            Padding = new Padding(12, 10, 12, 10),
        };

        status = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Состояние: ожидание запуска проверки (14 параметров)",
            Font = Theme.Small,
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            UseCompatibleTextRendering = true,
        };

        test = new UiButton(ButtonKind.Primary, "Тест").WithAutoWidth(100);
        print = new UiButton(ButtonKind.Secondary, "Печать").WithAutoWidth(100);
        close = new UiButton(ButtonKind.Outline, "Закрыть").WithAutoWidth(100);
        test.Dock = DockStyle.Right;
        print.Dock = DockStyle.Right;
        close.Dock = DockStyle.Right;

        // Dock.Right: первая добавленная кнопка становится правой.
        // Итог слева направо: [статус] Тест | Печать | Закрыть.
        actions.Controls.Add(status);
        actions.Controls.Add(test);
        actions.Controls.Add(print);
        actions.Controls.Add(close);

        print.Enabled = false;
        test.Click += (_, _) => _ = RunAsync();
        print.Click += (_, _) =>
        {
            if (_results != null && !_running)
                PrintRequested?.Invoke(this, EventArgs.Empty);
        };
        close.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);

        return actions;
    }

    public async Task RunAsync()
    {
        if (_running) return;

        _running = true;
        _cts = new CancellationTokenSource();
        _results = null;
        LastRunAt = null;
        ProxyDetected = _proxy.IsConfigured;
        _banner.Visible = ProxyDetected;
        _testButton.Enabled = false;
        _printButton.Enabled = false;
        _status.Text = "Выполняется диагностика 14 параметров ПК и сетевых подключений...";

        foreach (var led in _leds.Values)
            led.State = LedState.Gray;

        var progress = new Progress<(int Number, CheckResult Result)>(OnCheckCompleted);
        Action<int> started = number =>
        {
            if (IsHandleCreated)
                BeginInvoke(new Action(() => SetLed(number, LedState.Running)));
        };

        var runner = new CheckRunner(_checks, progress, started);

        try
        {
            var results = await runner.RunAllAsync(_cts.Token).ConfigureAwait(true);
            _results = results;
            LastRunAt = DateTime.Now;

            foreach (var result in results)
            {
                if (ContainsProxySign(result))
                {
                    ProxyDetected = true;
                    break;
                }
            }
            _banner.Visible = ProxyDetected;

            int passed = results.Count(r => r.Status == CheckStatus.Success);
            _status.Text = $"Проверка завершена ({LastRunAt:HH:mm:ss}): успешно {passed} из {_checks.Count}";
        }
        catch (OperationCanceledException)
        {
            _status.Text = "Проверка отменена";
        }
        finally
        {
            _running = false;
            _testButton.Enabled = true;
            _printButton.Enabled = _results != null;
            _cts.Dispose();
            _cts = null;
        }
    }

    /// <summary>
    /// Повторно выполняет одну проверку и обновляет её диод/строку отчёта.
    /// Нужен вкладке «Настройка» после успешного действия, чтобы не запускать
    /// все 14 проверок и не показывать пользователю устаревший результат.
    /// </summary>
    public async Task<CheckResult?> RunSingleAsync(int number)
    {
        if (_running) return null;
        var check = _checks.FirstOrDefault(c => c.Number == number);
        if (check == null) return null;

        _running = true;
        _cts = new CancellationTokenSource();
        _testButton.Enabled = false;
        _printButton.Enabled = false;
        _status.Text = $"Повторная проверка №{number:00}: {check.DisplayName}…";

        var progress = new Progress<(int Number, CheckResult Result)>(OnCheckCompleted);
        Action<int> started = n =>
        {
            if (IsHandleCreated)
                BeginInvoke(new Action(() => SetLed(n, LedState.Running)));
        };
        var runner = new CheckRunner(_checks, progress, started);
        try
        {
            var result = await runner.RunCheckAsync(number, _cts.Token).ConfigureAwait(true);
            MergeResult(number, result);
            if (ContainsProxySign(result))
            {
                ProxyDetected = true;
                _banner.Visible = true;
            }
            if (_results != null) LastRunAt = DateTime.Now;
            _status.Text = $"Проверка №{number:00} завершена ({DateTime.Now:HH:mm:ss}): " +
                StatusText(result.Status);
            _printButton.Enabled = _results != null;
            return result;
        }
        catch (OperationCanceledException)
        {
            _status.Text = "Проверка отменена";
            return null;
        }
        finally
        {
            _running = false;
            _testButton.Enabled = true;
            _cts.Dispose();
            _cts = null;
        }
    }

    private void MergeResult(int number, CheckResult result)
    {
        if (_results == null) return;
        var merged = _results.ToList();
        int index = -1;
        for (int i = 0; i < _checks.Count; i++)
        {
            if (_checks[i].Number == number) { index = i; break; }
        }
        if (index < 0) return;
        while (merged.Count <= index)
            merged.Add(new CheckResult(CheckStatus.Skipped, "Не проверялось", TimeSpan.Zero,
                new Dictionary<string, string>()));
        merged[index] = result;
        _results = merged;
    }

    private static string StatusText(CheckStatus status) => status switch
    {
        CheckStatus.Success => "успешно",
        CheckStatus.Fail => "ошибка",
        CheckStatus.Skipped => "пропущена",
        _ => "выполняется",
    };

    private void OnCheckCompleted((int Number, CheckResult Result) item)
    {
        var state = item.Result.Status switch
        {
            CheckStatus.Success => LedState.Green,
            CheckStatus.Fail => LedState.Red,
            _ => LedState.Gray,
        };
        SetLed(item.Number, state);
    }

    private void SetLed(int number, LedState state)
    {
        if (_leds.TryGetValue(number, out var led))
            led.State = state;
    }

    private static bool ContainsProxySign(CheckResult result)
    {
        if (result.Message.Contains("подмен", StringComparison.OrdinalIgnoreCase) ||
            result.Message.Contains("proxy", StringComparison.OrdinalIgnoreCase) ||
            result.Message.Contains("прокси", StringComparison.OrdinalIgnoreCase) ||
            result.Message.Contains("DLP", StringComparison.OrdinalIgnoreCase))
            return true;

        foreach (var pair in result.Details)
        {
            // Ключ присутствует всегда; баннер нужен только при несовпадении.
            if (pair.Key.Contains("HostNameMismatch", StringComparison.OrdinalIgnoreCase)
                && bool.TryParse(pair.Value, out bool mismatch) && mismatch)
                return true;

            if (pair.Value.Contains("прокси", StringComparison.OrdinalIgnoreCase) ||
                pair.Value.Contains("proxy", StringComparison.OrdinalIgnoreCase) ||
                pair.Value.Contains("DLP", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
