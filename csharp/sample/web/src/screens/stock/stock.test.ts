import { expect, test } from "@ishibashi0112/cavo/test";
import * as fc from "fast-check";
import type { Page } from "@playwright/test";
import { createBridge } from "../../bridge.generated.ts";
import { toCsv } from "../../shared/csv.ts";

const row = (page: Page, partNo: string) => page.getByRole("row", { name: partNo });
const rows = (page: Page) => page.getByTestId("parts-table").locator("tbody tr");

/** 画面を開いて、その部品の編集を出す */
async function edit(page: Page, partNo: string) {
  await page.getByRole("button", { name: partNo }).click();
}

test.beforeEach(({ app }) => app.open("stock"));

test("STOCK-01 品番か品名の一部で探せる。英字の大文字と小文字は区別しない", async ({ page }) => {
  await page.getByTestId("parts-keyword").fill("br-6");
  await expect(rows(page)).toHaveCount(2);
  await page.getByTestId("parts-keyword").fill("ボルト");
  await expect(rows(page)).toHaveText([/BT-M08-25/]);
});

test("STOCK-02 在庫の状態で絞り込める", async ({ page }) => {
  await page.getByTestId("parts-status").selectOption("在庫切れ");
  await expect(rows(page)).toHaveText([/GS-P40/]);
});

test("STOCK-03 条件に合う部品が無いときは、そのことと、次にすることを表に出す", async ({ page }) => {
  await page.getByTestId("parts-keyword").fill("無い部品");
  await expect(rows(page)).toHaveText(["条件に合う部品がありません。キーワードか状態を変えてください。"]);
});

test("STOCK-04 条件を続けて変えたら、前の条件の結果が遅れて届いても、最後の条件の結果を出す", async ({ app, page }) => {
  await expect(rows(page)).toHaveCount(6);
  const first = await app.hold("parts.search");
  await page.getByTestId("parts-keyword").fill("BR");
  await first.arrived();
  await page.getByTestId("parts-keyword").fill("ばね");
  await expect(rows(page)).toHaveText([/SP-2230/]);
  first.release();
  await createBridge(app).session.get(); // 前の応答が画面に届くまで待つ
  await expect(rows(page)).toHaveText([/SP-2230/]);
});

test("STOCK-05 在庫数と備考を保存すると、一覧の行と在庫の状態も変わる", async ({ page }) => {
  await edit(page, "BR-6204");
  await page.getByTestId("edit-qty").fill("19");
  await page.getByTestId("edit-note").fill("棚を移した");
  await page.getByTestId("edit-save").click();
  await expect(page.getByTestId("edit-saved")).toBeVisible();
  await expect(row(page, "BR-6204")).toContainText(/19.*残りわずか.*棚を移した/);
});

test("STOCK-06 在庫数がマイナスなら、保存せずに、在庫数の欄の下に理由を出す", async ({ page }) => {
  await edit(page, "BR-6204");
  await page.getByTestId("edit-qty").fill("-1");
  await page.getByTestId("edit-save").click();
  await expect(page.getByTestId("edit-qty-error")).toHaveText("在庫数は 0 以上で入力してください");
  await expect(row(page, "BR-6204")).toContainText("128");
});

test("STOCK-07 備考の前後の空白は、保存するときに取る", async ({ app, page }) => {
  await edit(page, "BR-6204");
  await page.getByTestId("edit-note").fill("　棚 A \n");
  await page.getByTestId("edit-save").click();
  await expect(page.getByTestId("edit-saved")).toBeVisible();
  const { items } = await createBridge(app).parts.search({ keyword: "BR-6204" });
  expect(items[0]?.note).toBe("棚 A");
});

test("STOCK-08 開いた後にほかの人が保存していたら、上書きせずに知らせ、一覧を新しくする", async ({ app, page }) => {
  await edit(page, "BR-6204");
  const bridge = createBridge(app); // ほかの人の代わり
  const { items } = await bridge.parts.search({ keyword: "BR-6204" });
  await bridge.parts.save({ partNo: "BR-6204", qty: 7, updatedAt: items[0]!.updatedAt });

  await page.getByTestId("edit-qty").fill("200");
  await page.getByTestId("edit-save").click();
  await expect(page.getByTestId("edit-error")).toContainText("さんが保存しています");
  await expect(row(page, "BR-6204")).toContainText(/7.*残りわずか/);
});

test("STOCK-09 保存の応答を待つ間に別の部品を選んだら、応答が届いても、選んだ部品と入力の途中の値を変えない", async ({ app, page }) => {
  const save = await app.hold("parts.save");
  await edit(page, "BR-6204");
  await page.getByTestId("edit-qty").fill("5");
  await page.getByTestId("edit-save").click();
  await save.arrived();
  await edit(page, "BT-M08-25");
  await page.getByTestId("dialog-ok").click();
  const name = page.getByRole("heading", { level: 2 });
  await expect(name).toHaveText("六角ボルト M8×25");
  await page.getByTestId("edit-note").fill("書きかけ");

  save.release();
  await expect(row(page, "BR-6204")).toContainText("残りわずか"); // 応答が届いた
  await expect(name).toHaveText("六角ボルト M8×25");
  await expect(page.getByTestId("edit-note")).toHaveValue("書きかけ");
});

test("STOCK-10 保存の応答が届かなかったら、入力を残したまま、もう一度試すように伝える", async ({ app, page }) => {
  const save = await app.hold("parts.save");
  await edit(page, "BR-6204");
  await page.getByTestId("edit-qty").fill("5");
  await page.getByTestId("edit-save").click();
  await save.arrived();
  save.lose();
  await expect(page.getByTestId("edit-error")).toHaveText("保存できませんでした。もう一度試してください。");
  await expect(page.getByTestId("edit-qty")).toHaveValue("5");
  await expect(page.getByTestId("edit-save")).toBeEnabled();
});

test("STOCK-11 保存していない変更があるときに別の部品を選ぶと、捨ててよいかを確かめる", async ({ page }) => {
  await edit(page, "BR-6204");
  await page.getByTestId("edit-qty").fill("5");
  await edit(page, "GS-P40");
  await page.getByTestId("dialog-cancel").click();
  await expect(page.getByTestId("edit-qty")).toHaveValue("5");
  await edit(page, "GS-P40");
  await page.getByTestId("dialog-ok").click();
  await expect(page.getByTestId("edit-qty")).toHaveValue("0");
});

test("STOCK-12 表に出ている部品を、Excel で文字化けしない CSV で保存する", async ({ app, page }) => {
  await page.getByTestId("parts-keyword").fill("6305");
  await expect(rows(page)).toHaveCount(1);
  const { bytes } = await app.savedFile(() => page.getByTestId("parts-export").click());
  const csv = new TextDecoder("utf-8", { ignoreBOM: true }).decode(bytes); // 先頭の印を残して読む
  expect(csv).toBe("\uFEFF品番,品名,在庫数,単価,状態,備考\r\nBR-6305,深溝玉軸受 6305,14,920.5,残りわずか,次回入荷 1 月中旬\r\n"); // 印が無いと、Excel で文字化けする
});

test('STOCK-13 値にカンマ、改行、" が入っていても、CSV の列はずれない', async () => {
  const value = fc.string({ unit: fc.constantFrom(",", '"', "\n", "\r", "a", "あ") });
  const table = fc.integer({ min: 1, max: 4 }).chain((columns) => fc.array(fc.array(value, { minLength: columns, maxLength: columns }), { minLength: 1, maxLength: 4 }));
  await fc.assert(fc.property(table, (rows) => expect(readCsv(toCsv(rows))).toEqual(rows)));
});

/** CSV を読む。Excel と同じく、" で囲まれた中のカンマと改行は値の一部 */
function readCsv(text: string): string[][] {
  const rows: string[][] = [[]];
  for (const [, quoted, plain, end] of text.matchAll(/(?:"((?:[^"]|"")*)"|([^",\r\n]*))(,|\r\n)/g)) {
    rows.at(-1)!.push(quoted?.replaceAll('""', '"') ?? plain ?? "");
    if (end === "\r\n") rows.push([]);
  }
  return rows.slice(0, -1);
}
