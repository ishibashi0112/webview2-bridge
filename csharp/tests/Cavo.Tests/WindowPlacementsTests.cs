using System.Drawing;
using Xunit;

namespace Cavo.Tests;

/// <summary>窓の位置と大きさを覚える（WindowPlacements）。窓に当てはめるのは Cavo.WinForms の WindowMemory</summary>
public sealed class WindowPlacementsTests : IDisposable
{
    private static readonly Rectangle Main = new(0, 0, 1920, 1040);
    private static readonly Rectangle Right = new(1920, 0, 2560, 1400);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cavo-windows-" + Guid.NewGuid().ToString("N"));

    private string File => Path.Combine(_folder, "windows.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void 画面ごとに覚える()
    {
        new WindowPlacements(File).Save("stock", new WindowPlacement { Left = 10, Top = 20, Width = 1100, Height = 720, Maximized = true });
        new WindowPlacements(File).Save("stocktake", new WindowPlacement { Left = -5, Top = 0, Width = 800, Height = 600 });

        var stock = new WindowPlacements(File).Find("stock")!;
        Assert.Equal((10, 20, 1100, 720, true), (stock.Left, stock.Top, stock.Width, stock.Height, stock.Maximized));
        Assert.Equal(-5, new WindowPlacements(File).Find("stocktake")!.Left);
        Assert.Null(new WindowPlacements(File).Find("menu"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ 途中で切れた")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"stock":null}""")]
    [InlineData("""{"stock":{"Left":0,"Top":0}}""")]
    public void 壊れたファイルは覚えていないものとして扱い_次の保存で直る(string text)
    {
        Directory.CreateDirectory(_folder);
        System.IO.File.WriteAllText(File, text);
        Assert.Null(new WindowPlacements(File).Find("stock"));

        new WindowPlacements(File).Save("stock", new WindowPlacement { Width = 800, Height = 600 });
        Assert.Equal(800, new WindowPlacements(File).Find("stock")!.Width);
    }

    [Fact]
    public void 書けなくても例外を投げない()
    {
        Directory.CreateDirectory(File); // ファイルの場所に、同じ名前のフォルダがある
        new WindowPlacements(File).Save("stock", new WindowPlacement { Width = 800, Height = 600 });
        Assert.Null(new WindowPlacements(File).Find("stock"));
    }

    [Theory]
    [InlineData(100, 100, 1100, 720)] // ふつうの位置
    [InlineData(-7, 0, 974, 1047)] // 左半分に寄せた窓は、見えない枠の分だけはみ出す
    [InlineData(1500, 100, 1100, 720)] // 2 つのモニターにまたがる
    [InlineData(2000, 50, 2400, 1300)] // 右のモニター
    [InlineData(1000, 900, 1100, 720)] // 下にはみ出しているが、タイトルバーはつかめる
    public void つかめる位置ならそのまま(int left, int top, int width, int height)
    {
        var window = new Rectangle(left, top, width, height);
        Assert.Equal(window, WindowPlacements.Fit(window, [Main, Right]));
    }

    [Fact]
    public void 外したモニターの上なら_残ったモニターに収める()
    {
        Assert.Equal(new Rectangle(820, 50, 1100, 720), WindowPlacements.Fit(new Rectangle(2500, 50, 1100, 720), [Main]));
        Assert.Equal(Main, WindowPlacements.Fit(new Rectangle(2000, 50, 2400, 1300), [Main]));
    }

    [Theory]
    [InlineData(100, -500, 100, 0)] // タイトルバーが上に隠れている
    [InlineData(-1050, 100, 0, 100)] // 右端が少しだけ見えている
    [InlineData(1870, 100, 820, 100)] // 左端が少しだけ見えている
    public void つかめない位置なら_見える所へ戻す(int left, int top, int expectedLeft, int expectedTop)
    {
        Assert.Equal(new Rectangle(expectedLeft, expectedTop, 1100, 720), WindowPlacements.Fit(new Rectangle(left, top, 1100, 720), [Main]));
    }

    [Fact]
    public void 画面より大きい窓は_画面の大きさにする()
    {
        var notebook = new Rectangle(0, 0, 1366, 728);
        Assert.Equal(notebook, WindowPlacements.Fit(new Rectangle(0, 0, 1900, 1000), [notebook]));
    }
}
