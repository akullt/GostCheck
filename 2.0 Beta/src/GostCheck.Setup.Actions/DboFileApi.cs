using System.Net.Http;
using System.Text.Json;

namespace GostCheck.Setup.Actions;

/// <summary>Доступ к файлам документации ДБО через публичный API (без авторизации).</summary>
public static class DboFileApi
{
    public const string BaseUrl = "https://corporate.psbank.ru/capi-filecategories/FileCategories";

    public sealed record DboFile(int Id, string Name, string Extension, long Size);

    public static async Task<List<DboFile>> GetFilesAsync(HttpClient http, CancellationToken ct)
    {
        string json = await http.GetStringAsync(BaseUrl + "/categorizedFiles", ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        var result = new List<DboFile>();
        foreach (var category in doc.RootElement.EnumerateArray())
        {
            if (!category.TryGetProperty("subCategories", out var subs)) continue;
            foreach (var sub in subs.EnumerateArray())
            {
                if (!sub.TryGetProperty("files", out var files)) continue;
                foreach (var file in files.EnumerateArray())
                {
                    int id = file.TryGetProperty("fileId", out var idNode) ? idNode.GetInt32() : 0;
                    string name = file.TryGetProperty("fileName", out var nameNode)
                        ? nameNode.GetString() ?? string.Empty : string.Empty;
                    string ext = file.TryGetProperty("extension", out var extNode)
                        ? extNode.GetString() ?? string.Empty : string.Empty;
                    long size = file.TryGetProperty("size", out var sizeNode) ? sizeNode.GetInt64() : 0;
                    if (id > 0) result.Add(new DboFile(id, name, ext, size));
                }
            }
        }
        return result;
    }

    public static async Task<byte[]> DownloadAsync(HttpClient http, int fileId, CancellationToken ct)
    {
        string url = $"{BaseUrl}/{fileId}/fileContent";
        string text = (await http.GetStringAsync(url, ct).ConfigureAwait(false)).Trim();
        if (text.StartsWith("\"") && text.EndsWith("\""))
            text = text.Substring(1, text.Length - 2);
        return Convert.FromBase64String(text);
    }
}
