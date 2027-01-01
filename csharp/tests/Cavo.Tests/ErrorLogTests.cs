using Xunit;

namespace Cavo.Tests;

public sealed class ErrorLogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cavo-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void 一日一つのファイルに足していく()
    {
        var log = new ErrorLog(Path.Combine(_folder, "logs"));
        log.Write("stock parts.search", new InvalidOperationException("DB につながりません"));
        log.Write("stock parts.save", new InvalidOperationException("2 件目"));

        var text = File.ReadAllText(Assert.Single(Directory.GetFiles(log.Folder, "error-*.log")));
        Assert.Contains("stock parts.search", text);
        Assert.Contains("InvalidOperationException: DB につながりません", text);
        Assert.Contains("2 件目", text);
    }

    [Fact]
    public void 書けなくても例外を投げない()
    {
        Directory.CreateDirectory(_folder);
        var file = Path.Combine(_folder, "file");
        File.WriteAllText(file, "");
        new ErrorLog(Path.Combine(file, "logs")).Write("起動", new InvalidOperationException()); // ファイルの下にフォルダは作れない
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
