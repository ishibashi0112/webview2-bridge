using Xunit;

namespace Cavo.Tests;

public sealed class JsonSettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cavo-" + Guid.NewGuid().ToString("N"));

    public sealed class Settings
    {
        public string TnsAdmin { get; set; } = "";
        public bool TimingLog { get; set; }
        public int Port { get; set; } = 80;
    }

    [Fact]
    public void ファイルが無ければ既定値()
    {
        var settings = JsonSettings.Load<Settings>(Path.Combine(_folder, "App.settings.json"));
        Assert.Equal(80, settings.Port);
    }

    [Fact]
    public void コメントと最後のカンマを許し_名前の大文字小文字を区別しない()
    {
        var settings = JsonSettings.Parse<Settings>("""
            {
              // Oracle の設定
              "TNSAdmin": "C:\\oracle\\network\\admin",
              "timingLog": true,
            }
            """, "App.settings.json");
        Assert.Equal(@"C:\oracle\network\admin", settings.TnsAdmin);
        Assert.True(settings.TimingLog);
    }

    [Fact]
    public void パスの円記号が1つなら_行と直し方を出す()
    {
        var text = "{\n  \"timingLog\": true,\n  \"tnsAdmin\": \"C:\\oracle\\network\"\n}";
        var path = Path.Combine(_folder, "App.settings.json");
        var ex = Assert.Throws<StartupException>(() => JsonSettings.Parse<Settings>(text, path));
        Assert.Contains("App.settings.json の 3 行目が読めません", ex.Message);
        Assert.Contains("\"tnsAdmin\": \"C:\\oracle\\network\"", ex.Message);
        Assert.Contains("2 つ重ねて", ex.Message);
        Assert.Contains($"場所: {path}", ex.Message);
    }

    [Fact]
    public void 値の形が違えば_項目の名前を出す()
    {
        var ex = Assert.Throws<StartupException>(() => JsonSettings.Parse<Settings>("{\n  \"port\": \"8080\"\n}", "App.settings.json"));
        Assert.Contains("2 行目", ex.Message);
        Assert.Contains("項目 port の値の形が違います", ex.Message);
    }

    [Fact]
    public void カンマの抜けなど_そのほかの誤り()
    {
        var ex = Assert.Throws<StartupException>(() => JsonSettings.Parse<Settings>("{\n  \"port\": 1\n  \"timingLog\": true\n}", "App.settings.json"));
        Assert.Contains("3 行目", ex.Message);
        Assert.Contains(", で区切ります", ex.Message);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
