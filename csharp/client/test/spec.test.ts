import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { after, describe, test } from "node:test";
import { fileURLToPath } from "node:url";
import { checkSpecs } from "../lib/spec.mjs";

const roots: string[] = [];

/** 一時フォルダに、仕様とテストのあるアプリを作る */
function app(files: Record<string, string>): string {
  const root = mkdtempSync(join(tmpdir(), "cavo-spec-"));
  roots.push(root);
  for (const [name, text] of Object.entries(files)) {
    mkdirSync(dirname(join(root, name)), { recursive: true });
    writeFileSync(join(root, name), text);
  }
  return root;
}

after(() => roots.forEach((root) => rmSync(root, { recursive: true })));

describe("仕様とテストの照らし合わせ", () => {
  test("1 行ずつに同じ名前のテストがあればよい。C# のテストと、人が確かめる決まりも数える", () => {
    const { rules, byHand, problems } = checkSpecs(
      app({
        "app/web/src/screens/stock/spec.md": "# 在庫\r\n\r\n説明\r\n\r\n- STOCK-01 在庫数は 0 以上\r\n  - 例: 補足は字下げして書く\r\n- STOCK-02 \"残り\" を出す\r\n- STOCK-03 合計は税込み\r\n- STOCK-04 印刷できる（人が確かめる: プリンターが要る）\r\n",
        "app/web/src/screens/stock/stock.test.ts": "test(\"STOCK-01 在庫数は 0 以上\", () => {});\ntest('STOCK-02 \"残り\" を出す', () => {});",
        "app/Stock.Tests/PriceTests.cs": '[Fact(DisplayName = "STOCK-03 合計は税込み")]\npublic void Total() {}',
      }),
    );
    assert.deepEqual(problems, []);
    assert.equal(rules.length, 4);
    assert.deepEqual(byHand.map((r) => r.id), ["STOCK-04"]);
  });

  test("テストの無い決まり、仕様に無い番号、文の違い、番号の無い決まり、番号の重なりを、場所つきで知らせる", () => {
    const { problems } = checkSpecs(
      app({
        "a/spec.md": "- A-1 保存できる\n- A-2 新しい文\n- 番号を忘れた\n- A-1 重なった\n",
        "a/a.test.ts": 'test("A-2 古い文", () => {});\ntest("A-9 消した決まり", () => {});',
      }),
    );
    assert.equal(problems.length, 5);
    assert.match(problems[0]!, /^a\/spec\.md:3 番号がありません/);
    assert.match(problems[1]!, /^a\/spec\.md:4 番号 A-1 は a\/spec\.md:1 でも使っています/);
    assert.match(problems[2]!, /^a\/a\.test\.ts:1 仕様と文が違います[^]+仕様  : A-2 新しい文\n +テスト: A-2 古い文/);
    assert.match(problems[3]!, /^a\/a\.test\.ts:2 仕様に無い番号です: A-9 消した決まり/);
    assert.match(problems[4]!, /^a\/spec\.md:1 テストがありません: A-1 保存できる/);
  });

  test("止めたテストと、コメントにしたテストは数えない。テストの名前でない文字列（品番など）は見ない。node_modules の中は見ない", () => {
    const { problems } = checkSpecs(
      app({
        "spec.md": "- B-1 一\n- B-2 二\n- B-3 三\n",
        "b.test.ts": 'test.skip("B-1 一", () => {});\nexpect(x).toHaveText("BR-6204 の在庫");\n// test("B-2 二", () => {});\nconst url = "http://example.com"; // 文字列の中の // はコメントではない',
        "B.Tests/B.cs": '[Fact(DisplayName = "B-3 三", Skip = "後で")]',
        "node_modules/x/b.test.ts": 'test("B-2 二", () => {});',
      }),
    );
    assert.deepEqual(
      problems.map((p) => p.replace(/ [^ ]+$/, "")),
      ["b.test.ts:1 テストが止めてあります（skip）: B-1", "spec.md:2 テストがありません: B-2", "B.Tests/B.cs:1 テストが止めてあります（skip）: B-3"],
    );
  });

  test("コマンドは、合っていれば 0、違えば 1 で終わる", () => {
    const run = (root: string) => execFileSync(process.execPath, [join(dirname(fileURLToPath(import.meta.url)), "..", "bin", "cavo.mjs"), "spec", root], { encoding: "utf8", stdio: "pipe" });
    assert.match(run(app({ "a.ts": "" })), /まだありません/);
    assert.throws(() => run(app({ "spec.md": "- C-1 一\n" })), (e: { status: number; stderr: string }) => e.status === 1 && /テストがありません: C-1 一/.test(e.stderr));
  });
});
