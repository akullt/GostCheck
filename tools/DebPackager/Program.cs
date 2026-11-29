using System.Formats.Tar;
using System.IO.Compression;
using System.Text;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: DebPackager <publishDir> <output.deb> [version]");
    return 1;
}

string publishDir = Path.GetFullPath(args[0]);
string outputDeb = Path.GetFullPath(args[1]);
string version = args.Length > 2 ? args[2] : "1.0.0";
string binary = Path.Combine(publishDir, "gostcheck");
if (!File.Exists(binary))
{
    Console.Error.WriteLine("Не найден исполняемый файл: " + binary);
    return 1;
}

string work = Path.Combine(Path.GetTempPath(), "gostcheck-deb-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(work);
try
{
    string controlDir = Path.Combine(work, "control");
    string dataDir = Path.Combine(work, "data");
    Directory.CreateDirectory(controlDir);
    Directory.CreateDirectory(Path.Combine(dataDir, "usr", "bin"));
    Directory.CreateDirectory(Path.Combine(dataDir, "usr", "share", "doc", "gostcheck"));

    string controlText = string.Join("\n",
        "Package: gostcheck",
        "Version: " + version,
        "Section: utils",
        "Priority: optional",
        "Architecture: amd64",
        "Maintainer: Kulachinsky Aleksey <AVitalevich@outlook.com>",
        "Description: GostCheck - TLS GOST diagnostics for Astra Linux",
        " Console utility for express diagnostics of PSB Corporate workplace.",
        "") + "\n";
    File.WriteAllText(Path.Combine(controlDir, "control"), controlText, new UTF8Encoding(false));

    File.Copy(binary, Path.Combine(dataDir, "usr", "bin", "gostcheck"), true);
    File.WriteAllText(Path.Combine(dataDir, "usr", "share", "doc", "gostcheck", "README.txt"),
        "GostCheck for Astra Linux 1.7 (x86_64)\nRun: gostcheck\n", new UTF8Encoding(false));

    string controlTar = Path.Combine(work, "control.tar.gz");
    string dataTar = Path.Combine(work, "data.tar.gz");
    WriteTarGz(controlTar, new[]
    {
        (Path.Combine(controlDir, "control"), "control", 420),
    });
    WriteTarGz(dataTar, new[]
    {
        (Path.Combine(dataDir, "usr", "bin", "gostcheck"), "usr/bin/gostcheck", 493),
        (Path.Combine(dataDir, "usr", "share", "doc", "gostcheck", "README.txt"), "usr/share/doc/gostcheck/README.txt", 420),
    });

    WriteAr(outputDeb, new[]
    {
        ("debian-binary", Encoding.ASCII.GetBytes("2.0\n")),
        ("control.tar.gz", File.ReadAllBytes(controlTar)),
        ("data.tar.gz", File.ReadAllBytes(dataTar)),
    });

    Console.WriteLine("Создан пакет: " + outputDeb + " (" + new FileInfo(outputDeb).Length + " bytes)");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine("Ошибка сборки .deb: " + ex);
    return 1;
}
finally
{
    try { Directory.Delete(work, true); } catch { }
}

static void WriteTarGz(string path, (string File, string Name, int Mode)[] entries)
{
    using var output = File.Create(path);
    using var gzip = new GZipStream(output, CompressionLevel.Optimal);
    using var tar = new TarWriter(gzip, TarEntryFormat.Gnu);
    foreach (var (file, name, mode) in entries)
    {
        using var input = File.OpenRead(file);
        var entry = new GnuTarEntry(TarEntryType.RegularFile, name)
        {
            Mode = (UnixFileMode)mode,
            DataStream = input,
        };
        tar.WriteEntry(entry);
    }
}

static void WriteAr(string path, (string Name, byte[] Data)[] members)
{
    using var stream = File.Create(path);
    stream.Write(Encoding.ASCII.GetBytes("!<arch>\n"));
    foreach (var (name, data) in members)
    {
        string header = $"{name + "/",-16}{"0",-12}{"0",-6}{"0",-6}{"100644",-8}{data.Length,-10}`\n";
        stream.Write(Encoding.ASCII.GetBytes(header));
        stream.Write(data);
        if (data.Length % 2 != 0)
            stream.WriteByte((byte)'\n');
    }
}
