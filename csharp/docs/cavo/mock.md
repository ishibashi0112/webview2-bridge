# 仮のデータを C# の結果から作る

`pnpm dev` は C# なしで、`web/src/mock.ts` の仮のデータで画面を動かします。項目が少ないうちは手で書けば足ります。
手で書いた仮のデータが C# とずれていないかは、契約のテスト（`contractTests` の `mock`。[testing.md](testing.md)）が確かめます。
項目や計算が多くて手で書ききれない画面では、C# を実際に呼んだ結果を JSON に書き出して使い、
ずれたらテストが落ちるようにします。

## 1. テストを書く

`*.Contract` などの隣に、テストのプロジェクトを作ります。例は、アプリが見本（`Sample.*`、フォルダは `sample/`）の場合です。`Sample.Tests/Sample.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <!-- xunit はテスト専用で、配布物には入らない -->
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <RollForward>Major</RollForward>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsTestProject>true</IsTestProject>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.9.0" />
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="4.0.0" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\Sample.Impl\Sample.Impl.csproj" />
  </ItemGroup>
</Project>
```

`Sample.Tests/MockDataTests.cs`:

```csharp
using System.Runtime.CompilerServices;
using Cavo;
using Sample.Contract;
using Sample.Impl;
using Xunit;

public class MockDataTests
{
    [Fact]
    public async Task 仮のデータはCシャープの結果と同じ()
    {
        var api = new PartsApi(new SampleDatabase(), new FixedUser(new LoginUser("1001", "山田 太郎")));
        var expected = Json.Serialize(await api.SearchAsync(new SearchPartsRequest()));

        var path = MockPath("mock-parts.json");
        if (Environment.GetEnvironmentVariable("UPDATE_MOCK") == "1") File.WriteAllText(path, expected);
        Assert.True(File.Exists(path) && File.ReadAllText(path) == expected, $"{path} が C# の結果と違います。pnpm mock で作り直してください");
    }

    private static string MockPath(string name, [CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "web", "src", name));
}
```

今の日時のように、呼ぶたびに変わる値を結果に入れると、毎回落ちます。本物の DB にはつながず、決まったデータを返すクラスで呼びます。

## 2. コマンドを足す

`package.json` の `scripts` に `mock` を足し、`test` の最後に `&& dotnet test sample/Sample.Tests -nologo` を足します。

```json
"mock": "dotnet test sample/Sample.Tests -nologo --filter MockDataTests -e UPDATE_MOCK=1",
```

環境変数は `dotnet test -e 名前=値` で渡します。`名前=値 コマンド` の形は Windows の `pnpm` では動きません。

## 3. 画面から読む

`pnpm mock` で JSON ができます。`mock.ts` では、検索や保存の動きだけを書きます。

```ts
import partsJson from "./mock-parts.json";

const parts = (partsJson as SearchPartsResponse).items;
```

C# の処理か元のデータを変えたら `pnpm mock` で作り直し、JSON もコミットします。

## 保存や確定など、書く操作

番号を採る、いくつもの表をまとめて直すといった処理は、`mock.ts` で真似をしません。同じ業務の決まりを 2 か所に書くことになり、ずれていくためです。
仮のデータでは、試し方を伝えるエラーを返します。

```ts
save: () => {
  throw businessError("仮のデータでは保存できません。pnpm server と pnpm dev:http で試してください");
},
```

こうした処理は `contractTests` の `notMocked` に書き、画面のテストには `tag: "@csharp"` を付けます（[testing.md](testing.md)）。
`pnpm server` は本物の C# を仮の DB で動かすので、保存した後の表示まで確かめられます。見本の在庫の保存のように、値を 1 つ書き換えるだけなら `mock.ts` に書いて構いません。
