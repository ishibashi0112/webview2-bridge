# 契約（画面と C# の約束）

契約は `*.Contract` のプロジェクトに、C# の interface とクラスで書きます。ここが唯一の正で、ビルド（`pnpm gen`）すると次の 2 つが作り直されます。どちらも手で直しません。

- `web/src/bridge.generated.ts`: 画面側の型と `bridge`
- `docs/app.md`: 人が読む説明書。画面、処理、データの項目、通知、利用者に見せるエラーの一覧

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
    /// <summary>品番か品名の一部</summary>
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

## 説明（`///`）の書き方

`///` の説明は、画面側の型のコメントと `docs/app.md` の両方に写ります。コードを読まない人も `docs/app.md` を読むので、次のように書きます。

- interface とメソッドには必ず付ける。interface は業務の名前（「部品の在庫」）、メソッドは「何をして、何を返すか」。interface の説明は、最初の「。」か「（」の手前までが見出しになる
- 項目には、業務での呼び名を書く。単位、範囲、空や省略のときの意味も書く（「変更後の備考。省略すると消す」）。名前だけで分かる項目は省いてよい
- enum は、値の 1 つずつに付ける（「残りわずか（1〜19 個）」）
- 画面は、コンポーネントの `export default` の前の `/** */` に、その画面で何ができるかを書く
- `docs/app.md` の「使う処理」は画面のコードの `bridge.parts.search` を、「利用者に見せるエラー」は C# の `new BusinessException("...")` を拾ったもの。文面を変数で渡すと載らないので、投げる所に直接書く

## 変えるときに気をつけること

- 画面と C# は一緒に配るので、名前や型を変えてかまいません。直し忘れた画面は型チェックで見つかります
- 要求と応答のクラスは API ごとに作り、DB の表の形をそのまま出しません。表を変えるたびに画面が壊れるのを防ぎます
- 利用者を表す値（利用者の番号など）は要求に入れません（[launch.md](launch.md)）
