using System.Text;
using Xunit;

namespace Cavo.Tests;

/// <summary>画面の saveFile を受ける土台の機能。「名前を付けて保存」の代わりに、決まった場所を返す</summary>
public sealed class FileSaveApiTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cavo-" + Guid.NewGuid().ToString("N"));
    private readonly List<(string Title, string FileName)> _asked = new();
    private readonly List<string> _opened = new();
    private string? _answer;

    public FileSaveApiTests()
    {
        Directory.CreateDirectory(_folder);
        _answer = Path.Combine(_folder, "out.csv");
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private Dispatcher CreateDispatcher() => new Dispatcher().Register(new FileSaveApi(
        (title, fileName) =>
        {
            _asked.Add((title, fileName));
            return Task.FromResult(_answer);
        },
        path => _opened.Add(path)));

    private static string Request(string fileName, string content, bool open = false, string title = "") =>
        $$$"""{"jsonrpc":"2.0","id":1,"method":"cavo.saveFile","params":{"title":"{{{title}}}","fileName":{{{System.Text.Json.JsonSerializer.Serialize(fileName)}}},"content":"{{{Convert.ToBase64String(Encoding.UTF8.GetBytes(content))}}}","open":{{{(open ? "true" : "false")}}}}}""";

    [Fact]
    public async Task 選ばれた場所に書いて場所を返す()
    {
        var response = await CreateDispatcher().HandleAsync(Request("在庫.csv", "品番,数\nA-1,3\n"));
        Assert.Equal($$$"""{"jsonrpc":"2.0","id":1,"result":{"path":{{{System.Text.Json.JsonSerializer.Serialize(_answer)}}}}}""", response);
        Assert.Equal("品番,数\nA-1,3\n", File.ReadAllText(_answer!));
        Assert.Equal(("名前を付けて保存", "在庫.csv"), _asked.Single());
        Assert.Empty(_opened);
    }

    [Fact]
    public async Task 頼まれれば書いた後に開く()
    {
        await CreateDispatcher().HandleAsync(Request("在庫.csv", "x", open: true, title: "CSV で保存"));
        Assert.Equal("CSV で保存", _asked.Single().Title);
        Assert.Equal(_answer, _opened.Single());
    }

    [Fact]
    public async Task キャンセルなら書かずに場所を返さない()
    {
        _answer = null;
        var response = await CreateDispatcher().HandleAsync(Request("在庫.csv", "x", open: true));
        Assert.Equal("""{"jsonrpc":"2.0","id":1,"result":{}}""", response); // null の項目は JSON に出ない
        Assert.Empty(Directory.GetFiles(_folder));
        Assert.Empty(_opened);
    }

    [Fact]
    public async Task ファイル名に使えない文字は下線にしてから聞く()
    {
        await CreateDispatcher().HandleAsync(Request(" MOD/12:A?.xlsx ", "x"));
        Assert.Equal("MOD_12_A_.xlsx", _asked.Single().FileName);
    }

    [Fact]
    public async Task ファイル名が無ければ業務エラー()
    {
        var response = await CreateDispatcher().HandleAsync(Request("  ", "x"));
        Assert.Equal("""{"jsonrpc":"2.0","id":1,"error":{"code":-32010,"message":"ファイル名を指定してください。","data":{"field":"fileName"}}}""", response);
        Assert.Empty(_asked);
    }

    [Fact]
    public async Task 書けなければOSの文の業務エラー()
    {
        _answer = Path.Combine(_folder, "無いフォルダ", "out.csv");
        var response = await CreateDispatcher().HandleAsync(Request("在庫.csv", "x"));
        Assert.Contains("\"code\":-32010", response);
        Assert.Contains(_answer, response!.Replace("\\\\", "\\"));
    }
}
