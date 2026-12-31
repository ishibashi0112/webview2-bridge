using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;

namespace ProtoBridge.Tests;

/// <summary>
/// 自作の JSON が正しいかは、新しい .NET に標準で入っている System.Text.Json と同じ結果になるかで確かめる
/// （.NET Framework 4.8 には無いので本体では使えず、テストの物差しとしてだけ使う）。
/// </summary>
public class JsonTests
{
    private static readonly JsonSerializerOptions Standard = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private static Everything Sample() => new()
    {
        Text = "改行\n\t\"引用\" \\ / 𠮷野家 🍣 \u0001 \u2028",
        Flag = true,
        Int = int.MinValue,
        Long = 9007199254740991,
        Double = 0.1,
        Decimal = 1234567.8900m,
        At = new DateTime(2026, 12, 31, 9, 5, 7),
        Color = Color.濃い青,
        Children = [new Child { PartNo = "A", Qty = 1, Children = [new Child { PartNo = "B" }] }],
        Counts = new() { ["x"] = 1, ["名 前"] = 2 },
        OptionalInt = 0,
        OptionalList = [""],
    };

    [Fact]
    public void Write_Is_Read_The_Same_By_The_Standard_Library()
    {
        var ours = Json.Serialize(Sample());
        var back = JsonSerializer.Deserialize<Everything>(ours, Standard);
        Assert.Equal(JsonSerializer.Serialize(Sample(), Standard), JsonSerializer.Serialize(back, Standard));
    }

    [Fact]
    public void Read_Understands_The_Standard_Library()
    {
        var back = Json.Deserialize<Everything>(JsonSerializer.Serialize(Sample(), Standard));
        Assert.Equal(JsonSerializer.Serialize(Sample(), Standard), JsonSerializer.Serialize(back, Standard));
    }

    [Fact]
    public void Null_Properties_Are_Omitted()
    {
        Assert.Equal("""{"partNo":"A","qty":0,"children":[]}""", Json.Serialize(new Child { PartNo = "A" }));
        Assert.Equal("{}", Json.Serialize(new EchoRequest()));
    }

    /// <summary>乱数で作った文字列を両方に読ませ、受け付けるか・同じ値になるかを比べる</summary>
    [Fact]
    public void Parser_Agrees_With_The_Standard_Library_On_Random_Input()
    {
        var random = new Random(20261231);
        string[] pieces =
        [
            "{", "}", "[", "]", ":", ",", "\"", "\"a\"", "\"\\u3042\"", "\"\\n\\/\"", "\"\\x\"", "\"\\u12\"", "true", "false", "null", "tru",
            "0", "-", "-0", "1", "01", "1.", ".5", "1.5", "1e3", "1E-2", "1e", "+1", " ", "\n", "\t", "\u00a0", "\u0001", "{\"a\":1}", "[1,2]", "//", "NaN",
        ];
        var accepted = 0;
        for (var i = 0; i < 50_000; i++)
        {
            var text = string.Concat(Enumerable.Range(0, random.Next(1, 8)).Select(_ => pieces[random.Next(pieces.Length)]));
            string? expected = null;
            try
            {
                using var document = JsonDocument.Parse(text);
                expected = Normalize(document.RootElement);
            }
            catch (System.Text.Json.JsonException)
            {
            }
            string? actual = null;
            try
            {
                actual = Normalize(Json.Parse(text));
            }
            catch (JsonException)
            {
            }
            Assert.True(expected == actual, $"入力: {text}\n標準: {expected}\n自作: {actual}");
            if (actual != null) accepted++;
        }
        Assert.True(accepted > 500, $"正しい JSON が少なすぎて比べた意味がない: {accepted}");
    }

    [Fact]
    public void Doubles_Survive_A_Round_Trip()
    {
        var random = new Random(1);
        var bytes = new byte[8];
        for (var i = 0; i < 100_000; i++)
        {
            random.NextBytes(bytes);
            var value = BitConverter.ToDouble(bytes);
            if (double.IsFinite(value)) Assert.Equal(value, Json.Deserialize<double>(Json.Serialize(value)));
        }
    }

    [Theory]
    [InlineData("""{"partNo":"A"}""", "qty")]
    [InlineData("""{"partNo":null,"qty":1,"children":[]}""", "partNo")]
    [InlineData("""{"partNo":"A","qty":"1","children":[]}""", "qty")]
    [InlineData("""{"partNo":"A","qty":1.5,"children":[]}""", "qty")]
    [InlineData("""{"partNo":"A","qty":2147483648,"children":[]}""", "qty")]
    [InlineData("""{"partNo":"A","qty":1,"children":[{"partNo":"B","qty":1,"children":[]},{"partNo":"C"}]}""", "children[1].qty")]
    [InlineData("""{"partNo":"A","qty":1,"children":[null]}""", "children[0]")]
    [InlineData("[]", "")]
    public void Mismatch_Reports_Where(string json, string path) =>
        Assert.Equal(path, Assert.Throws<JsonException>(() => Json.Deserialize<Child>(json)).Path);

    [Theory]
    [InlineData("\"0\"")]
    [InlineData("\"red\"")]
    [InlineData("\"Red, 濃い青\"")]
    public void Enum_Accepts_Only_Its_Names(string json) => Assert.Throws<JsonException>(() => Json.Deserialize<Color>(json));

    [Fact]
    public void Numbers_Written_By_JavaScript_Are_Accepted()
    {
        Assert.Equal(1000, Json.Deserialize<int>("1e3"));
        Assert.Equal(1e21, Json.Deserialize<double>("1e+21"));
        Assert.Equal(0.0000001m, Json.Deserialize<decimal>("1e-7"));
        Assert.Throws<JsonException>(() => Json.Deserialize<double>("1e999"));
        Assert.Throws<JsonException>(() => Json.Deserialize<decimal>("1e99"));
    }

    [Theory]
    [InlineData("2026-12-31", "2026-12-31T00:00:00")]
    [InlineData("2026-12-31T09:05", "2026-12-31T09:05:00")]
    [InlineData("2026-12-31T09:05:07", "2026-12-31T09:05:07")]
    [InlineData("2026-12-31T09:05:07.123", "2026-12-31T09:05:07.123")]
    public void Dates_Without_Offset_Stay_As_Written(string text, string written)
    {
        var value = Json.Deserialize<DateTime>($"\"{text}\"");
        Assert.Equal(DateTimeKind.Unspecified, value.Kind);
        Assert.Equal($"\"{written}\"", Json.Serialize(value));
    }

    [Theory]
    [InlineData("2026-12-31T00:05:07.000Z")]
    [InlineData("2026-12-31T09:05:07+09:00")]
    [InlineData("2026-12-30T19:05:07-05:00")]
    public void Dates_With_Offset_Become_Local_Time(string text)
    {
        var value = Json.Deserialize<DateTime>($"\"{text}\"");
        Assert.Equal(DateTimeKind.Local, value.Kind);
        Assert.Equal(new DateTime(2026, 12, 31, 0, 5, 7, DateTimeKind.Utc), value.ToUniversalTime());
    }

    [Theory]
    [InlineData("2026/12/31")]
    [InlineData("12-31-2026")]
    [InlineData("2026-13-01")]
    [InlineData("")]
    public void Other_Date_Formats_Are_Rejected(string text) => Assert.Throws<JsonException>(() => Json.Deserialize<DateTime>($"\"{text}\""));

    [Fact]
    public void Values_JavaScript_Cannot_Hold_Are_Rejected()
    {
        Assert.Throws<JsonException>(() => Json.Serialize(9007199254740992L));
        Assert.Throws<JsonException>(() => Json.Serialize(double.NaN));
    }

    [Fact]
    public void Deep_Or_Circular_Data_Fails_Instead_Of_Crashing()
    {
        Assert.Throws<JsonException>(() => Json.Parse(new string('[', 100_000)));
        var loop = new Child();
        loop.Children.Add(loop);
        Assert.Throws<JsonException>(() => Json.Serialize(loop));
    }

    [Fact]
    public void Broken_Surrogates_Are_Escaped()
    {
        Assert.Equal("\"\\ud842\"", Json.Serialize("\ud842"));
        Assert.Equal("\ud842", Json.Deserialize<string>("\"\\ud842\""));
    }

    private static string Normalize(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => "{" + string.Join(",", element.EnumerateObject().GroupBy(p => p.Name).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}:{Normalize(g.Last().Value)}")) + "}",
        JsonValueKind.Array => "[" + string.Join(",", element.EnumerateArray().Select(Normalize)) + "]",
        JsonValueKind.String => $"\"{element.GetString()}\"",
        JsonValueKind.Number => element.GetRawText(),
        _ => element.GetRawText(),
    };

    private static string Normalize(object? value) => value switch
    {
        null => "null",
        bool b => b ? "true" : "false",
        Dictionary<string, object?> map => "{" + string.Join(",", map.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}:{Normalize(p.Value)}")) + "}",
        List<object?> list => "[" + string.Join(",", list.Select(Normalize)) + "]",
        string s => $"\"{s}\"",
        _ => value.ToString()!,
    };
}
