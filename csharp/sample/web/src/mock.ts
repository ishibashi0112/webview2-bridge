import { businessError, type MockApi, type MockEmit } from "@ishibashi0112/cavo";
import type { BridgeApi, BridgeEvents, Part, PartStatus } from "./bridge.generated.ts";

const userName = "山田 太郎";

/** C# なしで画面を動かすための仮のデータ。Sample.Impl と同じ振る舞いにしておく */
export function createMock(emit: MockEmit<BridgeEvents>): MockApi<BridgeApi> {
  const parts: Part[] = [
    part("BR-6204", "深溝玉軸受 6204", 128, 480),
    part("BR-6305", "深溝玉軸受 6305", 14, 920.5, "次回入荷 1 月中旬"),
    part("BT-M08-25", "六角ボルト M8×25", 2400, 12.8),
    part("GS-P40", "O リング P40", 0, 65, "代替品 P40-V あり"),
    part("SP-2230", "圧縮ばね 22×30", 57, 210),
    part("VL-15A", "ボールバルブ 15A", 9, 3480),
  ];

  return {
    session: {
      get: () => ({ userName }),
    },
    parts: {
      search({ keyword = "", status }) {
        const word = keyword.trim().toLowerCase();
        const hit = (p: Part) => p.partNo.toLowerCase().includes(word) || p.name.toLowerCase().includes(word);
        return { items: parts.filter((p) => hit(p) && (!status || p.status === status)) };
      },
      save({ partNo, qty, note, updatedAt }) {
        if (qty < 0) throw businessError("在庫数は 0 以上で入力してください", "qty");
        const target = parts.find((p) => p.partNo === partNo);
        if (!target) throw businessError(`品番 ${partNo} は登録されていません`, "partNo");
        if (target.updatedAt !== updatedAt) throw businessError(`開いた後に ${target.updatedBy} さんが保存しています。閉じてから、もう一度選んでください`, "updatedAt");
        return Object.assign(target, { qty, note: note?.trim() || undefined, status: statusOf(qty), updatedAt: new Date().toISOString(), updatedBy: userName });
      },
    },
    stocktake: {
      async run() {
        for (const [i, p] of parts.entries()) {
          await new Promise((resolve) => setTimeout(resolve, 250));
          emit("stocktakeProgress", { percent: Math.floor(((i + 1) * 100) / parts.length), partNo: p.partNo });
        }
        return { count: parts.length, totalAmount: parts.reduce((sum, p) => sum + p.qty * p.unitPrice, 0) };
      },
    },
  };
}

function statusOf(qty: number): PartStatus {
  return qty === 0 ? "OutOfStock" : qty < 20 ? "Low" : "InStock";
}

function part(partNo: string, name: string, qty: number, unitPrice: number, note?: string): Part {
  return { partNo, name, qty, unitPrice, status: statusOf(qty), note, updatedAt: "2026-12-01T09:00:00", updatedBy: "佐藤 花子" };
}
