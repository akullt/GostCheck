using System.IO.Compression;
using System.Text.Json.Nodes;

namespace GostCheck.Setup.Actions;

/// <summary>Разбор CRX2/CRX3 и чтение манифеста расширения.</summary>
public static class CrxHelper
{
    public static int GetZipOffset(byte[] crx)
    {
        if (crx.Length < 12) throw new FormatException("Слишком короткий CRX");
        if (System.Text.Encoding.ASCII.GetString(crx, 0, 4) != "Cr24")
            throw new FormatException("Не CRX-файл");

        uint version = BitConverter.ToUInt32(crx, 4);
        int offset;
        if (version == 2)
        {
            // CRX2: magic/version/pubkey length/signature length + ключ + подпись
            uint pubKeyLength = BitConverter.ToUInt32(crx, 8);
            uint signatureLength = BitConverter.ToUInt32(crx, 12);
            offset = 16 + (int)pubKeyLength + (int)signatureLength;
        }
        else
        {
            // CRX3: 12-байтный заголовок + protobuf-блок длиной headerLength
            offset = 12 + (int)BitConverter.ToUInt32(crx, 8);
        }
        if (offset >= crx.Length || offset < 12)
            throw new FormatException("Некорректная длина заголовка CRX");
        return offset;
    }

    public static string ExtractVersion(byte[] crx)
    {
        int offset = GetZipOffset(crx);
        using var stream = new MemoryStream(crx, offset, crx.Length - offset, writable: false);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var entry = zip.GetEntry("manifest.json") ?? throw new FormatException("В CRX нет manifest.json");
        using var reader = new StreamReader(entry.Open());
        var manifest = JsonNode.Parse(reader.ReadToEnd()) ?? throw new FormatException("Пустой manifest.json");
        return manifest["version"]?.GetValue<string>() ?? string.Empty;
    }

    public static void ExtractTo(byte[] crx, string directory)
    {
        int offset = GetZipOffset(crx);
        Directory.CreateDirectory(directory);
        using var stream = new MemoryStream(crx, offset, crx.Length - offset, writable: false);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        foreach (var entry in zip.Entries)
        {
            string full = Path.GetFullPath(Path.Combine(directory, entry.FullName));
            if (!full.StartsWith(Path.GetFullPath(directory), StringComparison.Ordinal))
                throw new InvalidOperationException("Небезопасный путь в CRX: " + entry.FullName);
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(full);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            entry.ExtractToFile(full, overwrite: true);
        }
    }
}
