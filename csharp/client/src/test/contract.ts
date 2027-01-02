import { expect } from "@playwright/test";
import * as fc from "fast-check";
import { httpTransport } from "../http.ts";
import { mockTransport } from "../mock.ts";
import { BridgeError, errorCodes, type Transport } from "../transport.ts";
import { test } from "./app.ts";
import { startCsharp, type CsharpServer } from "./server.ts";
import { valueOf, type Contract } from "./values.ts";

export interface ContractTestsOptions {
  /** 実際にある値。キーは要求の項目の名前（partNo など）。でたらめな値に混ぜて使う。無いと、ほとんどが「登録されていません」で終わる */
  values?: Readonly<Record<string, readonly unknown[]>>;
  /** 送る前に、要求を直す。キーは "parts.save" の形。読んだばかりの更新日時を付ける、など。bridge は createBridge に渡せる */
  prepare?: Readonly<Record<string, (request: never, bridge: Transport) => unknown>>;
  /** 仮のデータ（mock.ts の createMock）。渡すと、C# と同じ答えを返すかも確かめる */
  mock?: (emit: never) => object;
  /** 仮のデータと比べない処理（仮のデータでは保存しない、など） */
  notMocked?: readonly string[];
  /** 試さない処理（機器を動かす、1 回に何分もかかる、など） */
  skip?: readonly string[];
  /** 処理ごとに試す回数。既定は 100。値は毎回同じなので、通ったり落ちたりはしない */
  runs?: number;
}

/**
 * 契約にあるすべての処理を、契約どおりのいろいろな値で呼び、想定外の例外にならない（結果か業務エラーが返る）ことを確かめる。
 * mock を渡すと、仮のデータが C# と同じ答えを返すかも確かめる（日時の値は比べない）。
 * 処理を足すと、テストも自動で増える。落ちたときは、いちばん簡単な値まで縮めて知らせる。
 *   contractTests(contract, { values: { partNo: ["BR-6204"] }, mock: createMock });
 */
export function contractTests(contract: Contract, options: ContractTestsOptions = {}): void {
  const { prepare = {}, mock, notMocked = [], skip = [], runs = 100 } = options;
  const unknown = [...Object.keys(prepare), ...notMocked, ...skip].filter((method) => !(method in contract.methods));
  if (unknown.length > 0) throw new Error(`契約に無い処理です: ${unknown.join("、")}`);

  for (const [method, type] of Object.entries(contract.methods)) {
    if (skip.includes(method)) continue;
    const compared = mock && !notMocked.includes(method);
    const title = `契約 ${method}: どんな値でも想定外のエラーにならない${compared ? "。仮のデータも同じ答えを返す" : ""}`;
    test(title, { tag: "@csharp" }, async ({ csharp }) => {
      test.slow();
      const connect = ({ url }: CsharpServer) => ({
        real: httpTransport({ baseUrl: `${url}/api` }),
        fake: compared ? mockTransport(mock as never, { delayMs: 0 }) : undefined,
      });
      const send = async (transport: Transport, request: unknown) => {
        const prepared = prepare[method] ? await prepare[method](request as never, transport) : request;
        return answer(transport.call(method, prepared));
      };
      const check = async ({ real, fake }: ReturnType<typeof connect>, request: unknown) => {
        const actual = await send(real, request);
        expect(actual, "C# で想定外のエラーが起きました").not.toHaveProperty("unexpected");
        if (fake) expect(await send(fake, request), "仮のデータ（Received）が C#（Expected）と違います").toEqual(actual);
      };

      const first = connect(csharp!);
      let failed = false;
      let retries = 0;
      await fc.assert(
        fc.asyncProperty(type === null ? fc.constant(undefined) : valueOf(contract, type, options.values ?? {}), async (request) => {
          if (!failed) return check(first, request).catch((error: unknown) => ((failed = true), Promise.reject(error)));
          // 落ちた値を簡単にしていく間は、保存した値が残らないよう、毎回新しい C# で試す。残っていると、関係の無い値まで落ちて見える
          if (retries++ >= 60) return;
          const fresh = await startCsharp();
          await check(connect(fresh), request).finally(() => fresh.stop());
        }),
        { numRuns: type === null ? 1 : runs, seed: 1 },
      );
    });
  }
}

/** 応答を、比べられる形にする。日時は呼ぶたびに変わるので、あることだけを比べる */
async function answer(call: Promise<unknown>): Promise<object> {
  try {
    const result = await call;
    return { result: JSON.parse(JSON.stringify(result ?? null), (_, value) => (typeof value === "string" && /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d/.test(value) ? "（日時）" : value)) as unknown };
  } catch (error) {
    if (!(error instanceof BridgeError)) throw error;
    const { code, message, field } = error;
    return code === errorCodes.business ? { businessError: message, field } : { unexpected: message, code };
  }
}
