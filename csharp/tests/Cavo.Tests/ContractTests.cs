using Cavo.TypeGen;
using Xunit;

namespace Cavo.Tests;

public class ContractTests
{
    private static readonly string TypeScript =
        TypeScriptWriter.Write(typeof(IEchoApi).Assembly, DocComments.Load("無いファイル.xml"));

    [Fact]
    public void Types_Map_To_TypeScript() => Assert.Contains(
        """
        export interface Everything {
          text: string;
          flag: boolean;
          int: number;
          long: number;
          double: number;
          decimal: number;
          at: IsoDateTime;
          color: Color;
          children: Child[];
          counts: Record<string, number>;
          optionalText?: string;
          optionalInt?: number;
          optionalColor?: Color;
          optionalChild?: Child;
          optionalList?: string[];
        }
        """.ReplaceLineEndings("\n"), TypeScript);

    [Fact]
    public void Enums_Become_A_List_And_A_Type() =>
        Assert.Contains("export const Color = [\"Red\", \"濃い青\"] as const;\nexport type Color = (typeof Color)[number];\n", TypeScript);

    [Fact]
    public void Methods_Map_To_TypeScript() => Assert.Contains(
        """
          echo: {
            everything(request: Everything): Promise<Everything>;
            find(request: EchoRequest): Promise<Child | null>;
            numbers(): Promise<number[]>;
            fail(request: EchoRequest): Promise<void>;
          };
        """.ReplaceLineEndings("\n"), TypeScript);

    /// <summary>自動テスト（contractTests）が値を作るのに使う。応答だけに出てくる型は入れない</summary>
    [Fact]
    public void Contract_Shape_Lists_Methods_And_Request_Types() => Assert.EndsWith(
        """
        export const contract = {
          /** 処理と、その要求の型 */
          methods: {
            "echo.everything": "Everything",
            "echo.find": "EchoRequest",
            "echo.numbers": null,
            "echo.fail": "EchoRequest",
          },
          /** 要求に出てくる型。? の付いた項目は省略できる */
          types: {
            Child: { partNo: "string", qty: "int", children: "Child[]" },
            Color,
            EchoRequest: { "text?": "string" },
            Everything: { text: "string", flag: "boolean", int: "int", long: "long", double: "number", decimal: "number", at: "dateTime", color: "Color", children: "Child[]", counts: "int{}", "optionalText?": "string", "optionalInt?": "int", "optionalColor?": "Color", "optionalChild?": "Child", "optionalList?": "string[]" },
          },
        } as const;

        """.ReplaceLineEndings("\n"), TypeScript);

    [Theory]
    [InlineData("PartNo", "partNo")]
    [InlineData("ID", "id")]
    [InlineData("URLPath", "urlPath")]
    [InlineData("A", "a")]
    [InlineData("品番", "品番")]
    public void Names_Become_Camel_Case(string csharp, string json) => Assert.Equal(json, ContractType.ToJsonName(csharp));

    [Theory]
    [InlineData(typeof(IObjectProperty), "HasObject.Value")]
    [InlineData(typeof(IComputed), "Computed.Total は { get; set; } にしてください")]
    [InlineData(typeof(INullableElement), "NullableElement.Names の要素に ? は付けられません")]
    [InlineData(typeof(INullableElementAndList), "NullableElementAndList.Names の要素に ? は付けられません")]
    [InlineData(typeof(INullableDisabled), "<Nullable>enable</Nullable>")]
    [InlineData(typeof(ITwoParameters), "引数は 1 つにまとめてください")]
    [InlineData(typeof(IStringParameter), "引数は自作のクラスにしてください")]
    [InlineData(typeof(ISynchronous), "Task か Task<T> を返してください")]
    [InlineData(typeof(IOverloaded), "同じ名前のメソッドが 2 つあります: run")]
    [InlineData(typeof(ISameJsonName), "JSON 名が同じプロパティ")]
    public void Unsupported_Contracts_Say_What_To_Fix(Type api, string message) =>
        Assert.Contains(message, Assert.Throws<ContractException>(() => ApiMethod.FromInterface(api)).Message);

    // public ではないので、上の TypeScript の生成には含まれない
    [BridgeApi("x")] private interface IObjectProperty { Task Run(HasObject request); }
    [BridgeApi("x")] private interface IComputed { Task<List<Computed>> Run(); }
    [BridgeApi("x")] private interface INullableElement { Task Run(NullableElement request); }
    [BridgeApi("x")] private interface INullableElementAndList { Task Run(NullableElementAndList request); }
    [BridgeApi("x")] private interface INullableDisabled { Task Run(NullableDisabled request); }
    [BridgeApi("x")] private interface ITwoParameters { Task Run(Child a, Child b); }
    [BridgeApi("x")] private interface IStringParameter { Task Run(string a); }
    [BridgeApi("x")] private interface ISynchronous { int Run(); }
    [BridgeApi("x")] private interface IOverloaded { Task Run(); Task RunAsync(Child a); }
    [BridgeApi("x")] private interface ISameJsonName { Task Run(SameJsonName request); }

    private sealed class HasObject { public object Value { get; set; } = 1; }
    private sealed class Computed { public int Total => 1; }
    private sealed class NullableElement { public List<string?> Names { get; set; } = []; }
    private sealed class NullableElementAndList { public List<string?>? Names { get; set; } }
    private sealed class SameJsonName { public int ID { get; set; } public int Id { get; set; } }

#nullable disable
    private sealed class NullableDisabled { public string Name { get; set; } }
#nullable restore
}
