# 仕様とテスト

画面の決まりを日本語で 1 行ずつ書き、**その 1 行と同じ名前のテスト**を書きます。決まりとテストがずれると、`pnpm check` が止めます。
人は決まりを読めばよく、テストのコードを読まなくても「この決まりは確かめてある」と分かります。

| テスト | 確かめること | 書く所 | 書く量 |
|---|---|---|---|
| 画面のテスト | 決まりどおりに動くか。画面を操作し、C# の処理まで通す | `web/src/screens/<画面>/<画面>.test.ts` | 決まり 1 行に 1 つ |
| 契約のテスト | すべての処理が、どんな値でも想定外のエラーにならないか。仮のデータが C# と同じ答えを返すか | `web/src/contract.test.ts` | アプリに 1 つ。処理を足すと自動で増える |

どちらも [Playwright](https://playwright.dev) で動き、同じテストを 2 つの相手に流します。

- `mock`: 仮のデータ（`mock.ts`）。画面だけの間違いを見つける
- `csharp`: 本物の C#（`*.WebHost`）。画面と C# のつなぎ目と、業務の処理の間違いを見つける

C# の処理も画面のテストで確かめられるので、C# のテストを別に書くのは、計算の組み合わせが多くて画面からでは試しきれないときだけで足ります。

## 決まりを書く（spec.md）

画面のフォルダに `spec.md` を置きます。見本の `web/src/screens/stock/spec.md` が例です。

```md
# 部品在庫の決まり

部品の在庫を探し、在庫数と備考を直す画面です。

## 直す

- STOCK-06 在庫数がマイナスなら、保存せずに、在庫数の欄の下に理由を出す
- STOCK-14 exe では保存する場所を選べて、保存した後に Excel で開く（人が確かめる）
```

- 行の初めの `- 番号 文` が決まり 1 つ。番号は `画面の短い名前-連番` で、アプリの中で重ならないようにする。消した番号は使い回さない
- **利用者から見えることを書く。** 「いつ、何をすると、どうなるか」を 1 行に 1 つ。クラスや関数の名前、色や位置は書かない
- うまくいく場合だけでなく、**入力が間違っている、結果が無い、ほかの人が先に直した、応答が遅い・届かない**場合も書く。間違いはここに多い
- 補足や例は、決まりの下に字下げして書く。字下げした行は確かめない
- 自動で確かめられないもの（exe の窓、印刷、機器）は、行の最後に `（人が確かめる）` と書く。`（人が確かめる: プリンターが要る）` のように理由も書ける

決まりを書いたら、**作る前に人に見せます。** 迷った所は質問にします。決まりが違っていれば、テストも画面も正しく作れません。

## テストを書く

```ts
import { expect, test } from "@ishibashi0112/cavo/test";

test("STOCK-06 在庫数がマイナスなら、保存せずに、在庫数の欄の下に理由を出す", async ({ app, page }) => {
  await app.open("stock");
  await page.getByRole("button", { name: "BR-6204" }).click();
  await page.getByTestId("edit-qty").fill("-1");
  await page.getByTestId("edit-save").click();
  await expect(page.getByTestId("edit-qty-error")).toHaveText("在庫数は 0 以上で入力してください");
});
```

- テストの名前は、決まりの行をそのまま写す。1 つの決まりにいくつもの場合があるときは、`test.describe("STOCK-06 …", () => { … })` の中に分けて書く
- 操作と確認は Playwright のもの（`page`、`expect`）をそのまま使う。Cavo が足すのは `app` だけ
- `waitForTimeout` で時間を待たない。`expect(...)` が、そうなるまで待つ
- **直すときは、先にテストを書いて落ちることを見てから直す。** 一度も落ちたことのないテストは、何も確かめていないことがある

### ほかの人が先に保存した、応答が遅い、届かない

```ts
// ほかの人が先に保存した: createBridge(app) は、画面の操作とは別に C# を呼ぶ
await createBridge(app).parts.save({ partNo: "BR-6204", qty: 7, updatedAt });

// 応答を止めておき、その間の操作を試す
const save = await app.hold("parts.save"); // 次の 1 回の応答を止める
await page.getByTestId("edit-save").click();
await save.arrived(); // 画面が呼んで、応答を待っている
save.release(); // 応答を届ける。save.lose() なら、届かなかったことにする
```

`saveFile` で保存したファイルの中身は、`app.savedFile(() => page.getByTestId("parts-export").click())` で受け取れます。

応答を待つ間の操作は、手で試しても再現しにくく、決まりから漏れやすい所です。保存や確定のある画面には、1 つは書きます。

### どんな値でも成り立つ決まり

「何が入っていても列がずれない」「並べ替えても件数は変わらない」のような決まりは、例を 2、3 個並べる代わりに [fast-check](https://fast-check.dev) で値を作って試します。落ちたときは、いちばん簡単な値まで縮めて教えてくれます。見本の `STOCK-13` が例です。

```ts
import * as fc from "fast-check";

await fc.assert(fc.property(fc.string(), (text) => expect(readCsv(toCsv([[text]]))).toEqual([[text]])));
```

fast-check 5 から `fc.assert` は `await` が要ります。

### 自動で見ているもの

テストに書かなくても、C# の想定外の例外と、画面の捕まえていないエラーが 1 つでもあれば、そのテストは落ちます。業務エラー（`BusinessException`）は落ちません。

### 相手を 1 つにする

仮のデータでは保存しない画面（[mock.md](mock.md)）のテストは、本物の C# だけに流します。

```ts
test("ORDER-03 確定すると番号が付く", { tag: "@csharp" }, async ({ app, page }) => { … });
```

## 契約のテスト

```ts
import { contractTests } from "@ishibashi0112/cavo/test";
import { contract } from "./bridge.generated.ts";
import { createMock } from "./mock.ts";

contractTests(contract, { values: { partNo: ["BR-6204", "GS-P40"] }, mock: createMock });
```

契約にある処理を 1 つずつ、契約どおりのいろいろな値（空、とても長い文、記号、全角の空白、絵文字、とても大きな数）で 100 回ずつ呼びます。

- `values`: 実際にある値。要求の項目の名前ごとに書く。無いと、ほとんどが「登録されていません」で終わり、その先を試せない
- `prepare`: 送る前に要求を直す。読んだばかりの更新日時を付ける、など（見本の `web/src/contract.test.ts`）
- `mock`: 渡すと、仮のデータが C# と同じ答えを返すかも確かめる。まねをしない処理は `notMocked` に書く
- `skip`: 試さない処理。機器を動かす、1 回に何分もかかる、など

落ちたら、出ている値（`Counterexample`）で C# の処理を直します。いちばん簡単な値まで縮めてあり、たいていはその 1 回の呼び出しで再現できます。「長すぎて DB に入らない」「大きすぎて足し算があふれる」のように利用者が直せることなら、`BusinessException` にします。

**テストの相手の `*.WebHost` は、必ず仮の DB かテスト用の DB につなぎます。** でたらめな値で保存も呼ぶので、本番の DB につないではいけません。

## 用意

見本を写して作ったアプリには、もう入っています。無いときは `web/playwright.config.ts` を作ります（ほかに要るものは [changes.md](changes.md) の 0.6.0）。

```ts
import { cavoTests } from "@ishibashi0112/cavo/test";

export default cavoTests({ server: "../Warehouse.WebHost" }); // 本物の C# を動かすプロジェクト
```

## 動かす

| したいこと | コマンド |
|---|---|
| 全部 | `pnpm check`（仕様との照らし合わせも行う） |
| 仕様とテストの照らし合わせだけ | `pnpm cavo spec` |
| 1 つのテストだけ | `web/` で `pnpm playwright test -g STOCK-06` |
| 仮のデータだけ | `web/` で `pnpm playwright test --project mock` |
| 画面を見ながら | `web/` で `pnpm playwright test --ui` |

- 画面の開発サーバーと C# のビルドは自動で行う。`pnpm dev` や `pnpm server` を動かしたままでもよい
- C# のサーバーはテストごとに起動し直すので、メモリに持つ仮の DB なら、前のテストで保存した値は残らない。本物の DB（テスト用）につなぐなら、使う行をテストの初めに作る
- 落ちたときは、`web/test-results/` にそのときの画面と、C# の記録 `csharp.log` が残る
- ブラウザは、Windows では入っている Edge を使う。Mac と Linux では、初めに一度 `web/` で `pnpm playwright install chromium`。別の場所にある Chromium を使うなら、環境変数 `CAVO_TEST_BROWSER` に実行ファイルの場所を入れる
- Node.js は 22.12 以降

## 照らし合わせで止まったとき

| 出る文 | すること |
|---|---|
| テストがありません | 決まりと同じ名前のテストを書く |
| 仕様と文が違います | どちらが正しいかを決める。決まりが変わったのなら、テストの名前だけでなく**中身も**直す |
| 仕様に無い番号です | 決まりを消したのなら、テストも消す。新しい決まりなら `spec.md` に足して人に見せる |
| テストが止めてあります | `skip` をやめて直す。自動で確かめられないなら `（人が確かめる）` にする |

**通すために決まりを緩めたり、テストの確認を減らしたりしません。** 決まりのほうを変えたいときは、理由を添えて人に聞きます。

## これで確かめられないこと

- exe の窓、「名前を付けて保存」、起動の引数、機器。Windows で動かして確かめる
- 画面の見た目の良し悪し、使いやすさ
- 決まりに書いていないこと。テストは、書いた決まりしか守らない
