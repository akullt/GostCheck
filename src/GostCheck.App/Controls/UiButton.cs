namespace GostCheck.App.Controls;

/// <summary>Визуальный вариант кнопки по прототипу интерфейса.</summary>
internal enum ButtonKind
{
    /// <summary>Основное действие — оранжевая заливка.</summary>
    Primary,

    /// <summary>Второстепенное действие — тёмно-синяя заливка.</summary>
    Secondary,

    /// <summary>Нейтральное действие — белая с серой рамкой.</summary>
    Outline,
}

/// <summary>
/// Кнопка в стиле прототипа: плоская заливка, подсветка при наведении,
/// осветление при отключении. Размеры задаются в логических единицах и
/// масштабируются вместе с формой (AutoScaleMode.Dpi).
/// </summary>
internal sealed class UiButton : Button
{
    private readonly ButtonKind _kind;

    public UiButton(ButtonKind kind, string text)
    {
        _kind = kind;

        Text = text;
        AutoSize = false;
        Size = new Size(150, 30);
        Font = Theme.Button;
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
        TextAlign = ContentAlignment.MiddleCenter;

        FlatAppearance.BorderSize = kind == ButtonKind.Outline ? 1 : 0;
        FlatAppearance.BorderColor = Theme.OutlineBorder;

        ApplyColors();
    }

    /// <summary>Автоподбор ширины под текст с внутренними отступами.</summary>
    public UiButton WithAutoWidth(int minWidth = 110)
    {
        var measured = TextRenderer.MeasureText(Text, Font).Width + 34;
        Width = Math.Max(minWidth, measured);
        return this;
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        ApplyColors();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (Enabled) BackColor = HoverBackColor();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        ApplyColors();
    }

    private void ApplyColors()
    {
        var (back, fore) = Enabled ? NormalColors() : DisabledColors();
        BackColor = back;
        ForeColor = fore;
    }

    private (Color Back, Color Fore) NormalColors() => _kind switch
    {
        ButtonKind.Primary => (Theme.Orange, Color.White),
        ButtonKind.Secondary => (Theme.Indigo, Color.White),
        _ => (Color.White, Theme.TextMain),
    };

    private (Color Back, Color Fore) DisabledColors() => _kind switch
    {
        ButtonKind.Primary => (Theme.Blend(Theme.Orange, Theme.ButtonBarBackground, 0.55f), Color.White),
        ButtonKind.Secondary => (Theme.Blend(Theme.Indigo, Theme.ButtonBarBackground, 0.55f), Color.White),
        _ => (Theme.Blend(Color.White, Theme.ButtonBarBackground, 0.35f), Theme.TextMuted),
    };

    private Color HoverBackColor() => _kind switch
    {
        ButtonKind.Primary => Theme.OrangeHover,
        ButtonKind.Secondary => Theme.IndigoLight,
        _ => Color.FromArgb(0xEE, 0xF2, 0xF6),
    };
}
