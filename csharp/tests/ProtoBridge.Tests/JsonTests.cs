using System.Text.Json;
using Xunit;

namespace ProtoBridge.Tests;

/// <summary>JSON そのものの正しさは System.Text.Json に任せ、ここでは契約の決まりどおりに設定できているかを確かめる</summary>
public class JsonTests
{
    [Fact]
    public void All_Types_Survive_A_Round_Trip()
    {
        var text = "改行\n\t\"引用\" \\ / 𠮷野家 🍣 \u0001 \u2028";
        var json = Json.Serialize(new Everything
        {
            Text = text,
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
        });
        var back = Json.Deserialize<Everything>(json);
        Assert.Equal(json, Json.Serialize(back));
        Assert.Equal((text, 1234567.8900m, Color.濃い青, "B", 2), (back.Text, back.Decimal, back.Color, back.Children[0].Children[0].PartNo, back.Counts["名 前"]));
        Assert.Contains("\"at\":\"2026-12-31T09:05:07\"", json);
        Assert.Contains("野家", json); // 日本語を \uXXXX にしない
    }

    [Fact]
    public void Null_Properties_Are_Omitted()
    {
        Assert.Equal("""{"partNo":"A","qty":0,"children":[]}""", Json.Serialize(new Child { PartNo = "A" }));
        Assert.Equal("{}", Json.Serialize(new EchoRequest()));
        Assert.Null(Json.Deserialize<EchoRequest>("""{"text":null}""").Text);
    }

    [Fact]
    public void Only_The_Declared_Type_Is_Written() =>
        Assert.Equal("""{"text":"a"}""", Json.Serialize<EchoRequest>(new SecretRequest { Text = "a", Secret = "画面に出さない" }));

    private sealed class SecretRequest : EchoRequest
    {
        public string Secret { get; set; } = "";
    }

    // 必須の値が無いときの場所は、それを持つはずのオブジェクトになる
    [Theory]
    [InlineData("""{"partNo":"A"}""", "$")]
    [InlineData("""{"partNo":null,"qty":1,"children":[]}""", "$.partNo")]
    [InlineData("""{"partNo":1,"qty":1,"children":[]}""", "$.partNo")]
    [InlineData("""{"partNo":"A","qty":"1","children":[]}""", "$.qty")]
    [InlineData("""{"partNo":"A","qty":null,"children":[]}""", "$.qty")]
    [InlineData("""{"partNo":"A","qty":1.5,"children":[]}""", "$.qty")]
    [InlineData("""{"partNo":"A","qty":2147483648,"children":[]}""", "$.qty")]
    [InlineData("""{"partNo":"A","qty":1,"children":[{"partNo":"B","qty":1,"children":[]},{"partNo":"C"}]}""", "$.children[1]")]
    [InlineData("""{"partNo":"A","qty":1,"children":[null]}""", "$.children")]
    [InlineData("[]", "$")]
    public void Mismatch_Reports_Where(string json, string path) =>
        Assert.StartsWith(path, Assert.Throws<JsonException>(() => Json.Deserialize<Child>(json)).Path);

    [Fact]
    public void Missing_Properties_Are_Named() =>
        Assert.Contains("'qty'", Assert.Throws<JsonException>(() => Json.Deserialize<Child>("""{"partNo":"A","children":[]}""")).Message);

    [Theory]
    [InlineData("0")]
    [InlineData("\"0\"")]
    [InlineData("\"Blue\"")]
    public void Enum_Accepts_Only_Its_Names(string json) => Assert.Throws<JsonException>(() => Json.Deserialize<Color>(json));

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
    public void Values_The_Screen_Cannot_Trust_Are_Not_Written()
    {
        Assert.Throws<JsonException>(() => Json.Serialize(9007199254740992L));
        Assert.Throws<JsonException>(() => Json.Serialize((Color)9));
        Assert.Throws<JsonException>(() => Json.Serialize(new Child { PartNo = null! }));
        Assert.Throws<JsonException>(() => Json.Serialize(new Child { Children = [null!] }));
        Assert.ThrowsAny<Exception>(() => Json.Serialize(double.NaN));
    }

    [Fact]
    public void Deep_Or_Circular_Data_Fails_Instead_Of_Crashing()
    {
        var nested = string.Concat(Enumerable.Repeat("""{"partNo":"","qty":0,"children":[""", 10_000));
        Assert.Throws<JsonException>(() => Json.Deserialize<Child>(nested));
        var loop = new Child();
        loop.Children.Add(loop);
        Assert.Throws<JsonException>(() => Json.Serialize(loop));
    }
}
