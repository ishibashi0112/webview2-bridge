import assert from "node:assert/strict";
import { describe, test } from "node:test";
import * as fc from "fast-check";
import { valueOf, type Contract } from "../src/test/values.ts";

const contract: Contract = {
  methods: { "echo.everything": "Everything" },
  types: {
    Child: { partNo: "string", qty: "int", children: "Child[]" },
    Color: ["Red", "Blue"],
    Everything: { long: "long", decimal: "number", at: "dateTime", flag: "boolean", color: "Color", children: "Child[]", counts: "int{}", "text?": "string", "child?": "Child" },
  },
};
const sample = (values = {}) => fc.sample(valueOf(contract, "Everything", values) as fc.Arbitrary<Record<string, any>>, { numRuns: 300, seed: 1 });

describe("契約どおりの値を作る", () => {
  test("型どおりの値になり、省略できる項目は、ある場合と無い場合の両方を作る。自分を子に持つ型でも終わる", async () => {
    const values = await sample();
    for (const v of values) {
      assert.ok(Number.isSafeInteger(v["long"]) && typeof v["decimal"] === "number" && typeof v["flag"] === "boolean" && ["Red", "Blue"].includes(v["color"]));
      assert.match(v["at"], /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d$/);
      assert.ok(Object.values(v["counts"]).every(Number.isInteger));
    }
    assert.ok(values.some((v) => "text" in v) && values.some((v) => !("text" in v)));
    assert.ok(values.some((v) => v["children"][0]?.children.length > 0));
  });

  test("実際にある値は、どの深さの項目でも、でたらめな値に混ぜて使う", async () => {
    const partNos = (await sample({ partNo: ["BR-1"] })).flatMap((v) => v["children"].map((c: { partNo: string }) => c.partNo) as string[]);
    assert.ok(partNos.includes("BR-1") && partNos.some((p) => p !== "BR-1"));
  });
});
