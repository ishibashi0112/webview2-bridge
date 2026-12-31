# 契約（画面と C# の約束）

契約は `Sample.Contract` に C# の interface とクラスで書きます。ここが唯一の正で、ビルドすると画面側の型
`sample/web/src/bridge.generated.ts` が作り直されます。このファイルは手で直しません。

```csharp
/// <summary>部品の在庫</summary>
[BridgeApi("parts")]                         // 画面側では bridge.parts
public interface IPartsApi
{
    /// <summary>品番か品名の一部で探す。空なら全件</summary>
    Task<SearchPartsResponse> SearchAsync(SearchPartsRequest request);   // bridge.parts.search({ ... })
}

public class SearchPartsRequest
{
    public string? Keyword { get; set; }     // ? が付くと省略できる
}
```

- メソッドは `Task` か `Task<T>` を返し、引数は 0 個か、自作のクラス 1 個。名前の末尾の `Async` は画面側では取れる
- クラスは引数なしで作れて、プロパティは `{ get; set; }`。画面側では先頭が小文字になる（`PartNo` → `partNo`）
- `?` を付けたものだけが省略できる。付いていない値が無いと、C# の実装に届く前にエラーになる
- 使えない型を書くと、場所と使える型を示してビルドが止まる

| C# | TypeScript | 補足 |
|---|---|---|
| `string` `bool` | `string` `boolean` | |
| `int` `long` `double` `decimal` | `number` | JavaScript の数値は約 15 桁まで正確。`long` は超えるとエラー。`decimal` は黙って丸まるので、16 桁以上なら `string` にする |
| `DateTime` | `IsoDateTime`（`string`） | 画面が `toISOString()`（UTC）で送っても、C# では現地時刻になる |
| `enum` | 名前の文字列 | 選択肢に使える一覧も同じ名前で出る |
| `List<T>` `Dictionary<string, T>` | `T[]` `Record<string, T>` | 要素に null は入れられない |
| 自作のクラス | `interface` | `///` のコメントも写る |

`DateTimeOffset`、`Guid`、`byte[]`、配列、`object`、`[Flags]` の enum は使えません。`List<T>` や `string` に置き換えます。

## 変えるときに気をつけること

- 画面と C# は一緒に配るので、名前や型を変えてかまいません。直し忘れた画面は型チェックで見つかります
- 要求と応答のクラスは API ごとに作り、DB の表の形をそのまま出しません。表を変えるたびに画面が壊れるのを防ぎます
- 利用者を表す値（利用者の番号など）は要求に入れません（[launch.md](launch.md)）
