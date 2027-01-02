namespace Cavo.Tests;

public enum Color
{
    /// <summary>赤</summary>
    Red,
    濃い青,
}

/// <summary>全種類の型</summary>
public class Everything
{
    public string Text { get; set; } = "";
    public bool Flag { get; set; }
    public int Int { get; set; }
    public long Long { get; set; }
    public double Double { get; set; }
    public decimal Decimal { get; set; }
    public DateTime At { get; set; }
    public Color Color { get; set; }
    public List<Child> Children { get; set; } = [];
    public Dictionary<string, int> Counts { get; set; } = [];
    public string? OptionalText { get; set; }
    public int? OptionalInt { get; set; }
    public Color? OptionalColor { get; set; }
    public Child? OptionalChild { get; set; }
    public List<string>? OptionalList { get; set; }
}

public class Child
{
    /// <summary>品番。<see cref="Everything"/> の子</summary>
    public string PartNo { get; set; } = "";
    public int Qty { get; set; }
    public List<Child> Children { get; set; } = [];
}

public class EchoRequest
{
    public string? Text { get; set; }
}

/// <summary>こだま（テスト用）。受けた値を返す</summary>
[BridgeApi("echo")]
public interface IEchoApi
{
    /// <summary>そのまま返す</summary>
    Task<Everything> EverythingAsync(Everything request);
    Task<Child?> FindAsync(EchoRequest request);
    Task<List<int>> Numbers();
    Task FailAsync(EchoRequest request);
}

[BridgeEvent("ping")]
public class Ping
{
    public int Count { get; set; }
}

public sealed class EchoApi : IEchoApi
{
    public Task<Everything> EverythingAsync(Everything request) => Task.FromResult(request);

    public Task<Child?> FindAsync(EchoRequest request) => Task.FromResult(request.Text == null ? null : new Child { PartNo = request.Text });

    public Task<List<int>> Numbers() => Task.FromResult(new List<int> { 1, 2 });

    // async を付けない実装が直接投げる場合と、await の後に投げる場合の両方を試す
    public Task FailAsync(EchoRequest request) => request.Text switch
    {
        "business" => throw new BusinessException("在庫が足りません", "qty"),
        "later" => Later(),
        _ => throw new InvalidOperationException("秘密の接続文字列"),
    };

    private static async Task Later()
    {
        await Task.Yield();
        throw new BusinessException("後から失敗");
    }
}
