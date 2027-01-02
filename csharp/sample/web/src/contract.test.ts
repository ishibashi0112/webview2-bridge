import { contractTests } from "@ishibashi0112/cavo/test";
import { contract, createBridge } from "./bridge.generated.ts";
import { createMock } from "./mock.ts";

contractTests(contract, {
  values: { partNo: ["BR-6204", "BR-6305", "BT-M08-25", "GS-P40", "SP-2230", "VL-15A"], keyword: ["br", "軸受", " 62", "ボルト"] },
  prepare: {
    // 開いたときの最終更新は、そのつど読んだものにする。でたらめな日時だと、いつも「開いた後に保存しています」で終わる
    "parts.save": async (request: { partNo: string; updatedAt: string }, bridge) => {
      const { items } = await createBridge(bridge).parts.search({ keyword: request.partNo });
      return { ...request, updatedAt: items.find((p) => p.partNo === request.partNo)?.updatedAt ?? request.updatedAt };
    },
  },
  mock: createMock,
});
