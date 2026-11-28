namespace GostCheck.App.Forms;

/// <summary>
/// Главное окно утилиты. На текущем этапе содержит только фирменный заголовок;
/// вкладки, диоды и кнопки добавляются на следующем шаге.
/// </summary>
internal sealed class MainForm : ChromeForm
{
    public MainForm()
    {
        TitleText = "Тест шифрованного канала TLS ГОСТ";
        ClientSize = new Size(880, 580);
        MinimumSize = new Size(760, 530);

        AddTitleButton("✕", "Закрыть").Click += (_, _) => Close();
    }
}
