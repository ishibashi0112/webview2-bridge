import { expect, test } from "@ishibashi0112/cavo/test";

test.beforeEach(({ app }) => app.open("stocktake"));

test("TANA-01 終わると、数えた部品の種類の数と、在庫金額の合計を出す", async ({ page }) => {
  await page.getByTestId("stocktake-start").click();
  await expect(page.getByTestId("stocktake-result")).toHaveText("6 種類、合計 148,337 円");
});

test("TANA-02 数えている間は、進み具合を出し、もう一度始められないようにする", async ({ app, page }) => {
  const run = await app.hold("stocktake.run");
  await page.getByTestId("stocktake-start").click();
  await expect(page.getByTestId("stocktake-start")).toBeDisabled();
  await expect(page.getByTestId("stocktake-progress")).toHaveAttribute("value", "100"); // 応答は止めてあるので、通知で進んだ
  run.release();
  await expect(page.getByTestId("stocktake-start")).toBeEnabled();
});

test("TANA-03 途中で失敗したら、そのことを伝え、もう一度始められるようにする", async ({ app, page }) => {
  const run = await app.hold("stocktake.run");
  await page.getByTestId("stocktake-start").click();
  await run.arrived();
  run.lose();
  await expect(page.getByTestId("stocktake-error")).toBeVisible();
  await expect(page.getByTestId("stocktake-start")).toBeEnabled();
});
