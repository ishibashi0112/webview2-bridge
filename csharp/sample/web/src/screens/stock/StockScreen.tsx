import { confirmDialog, hasUnsaved, saveFile } from "@ishibashi0112/cavo";
import { useEffect, useState } from "react";
import { PartStatus, type Part } from "../../bridge.generated.ts";
import { bridge } from "../../bridge.ts";
import { Header } from "../../shared/Header.tsx";
import { toCsv } from "../../shared/csv.ts";
import { messageOf, yen } from "../../shared/text.ts";
import { EditPanel } from "./EditPanel.tsx";

const statusLabels: Record<PartStatus, string> = { InStock: "在庫あり", Low: "残りわずか", OutOfStock: "在庫切れ" };

/** 部品の在庫を探し、在庫数と備考を直す。表は CSV で保存できる */
export default function StockScreen() {
  const [keyword, setKeyword] = useState("");
  const [status, setStatus] = useState<PartStatus | "">("");
  const [items, setItems] = useState<Part[]>();
  const [reloads, setReloads] = useState(0);
  // 編集している部品。絞り込みで一覧から消えても、編集は続けられる。
  // 開くたびに新しい { part } を作り、遅れて届いた保存の応答が、今開いているものの応答かを見分ける
  const [editing, setEditing] = useState<{ part: Part }>();
  const [error, setError] = useState<string>();

  useEffect(() => {
    let stale = false; // 後から打った条件の結果を、前の検索の遅れた応答で上書きしない
    const timer = setTimeout(async () => {
      try {
        const result = await bridge.parts.search({ keyword, status: status || undefined });
        if (stale) return;
        setItems(result.items);
        setError(undefined);
      } catch (e) {
        if (!stale) setError(messageOf(e));
      }
    }, 150);
    return () => {
      stale = true;
      clearTimeout(timer);
    };
  }, [keyword, status, reloads]);

  /** 編集する部品を替える。省略すると編集を閉じる */
  async function select(part?: Part) {
    if (part?.partNo === editing?.part.partNo) return;
    if (hasUnsaved() && !(await confirmDialog("変更を保存していません。捨ててもよいですか？", { ok: "捨てる" }))) return;
    setEditing(part && { part });
  }

  /** 表に出ている部品を CSV で保存する。exe では保存先を選んで Excel で開き、ブラウザではダウンロードになる */
  async function exportCsv() {
    const rows = (items ?? []).map((p) => [p.partNo, p.name, String(p.qty), String(p.unitPrice), statusLabels[p.status], p.note ?? ""]);
    try {
      await saveFile({
        title: "部品在庫を CSV で保存",
        fileName: "部品在庫.csv",
        content: "\uFEFF" + toCsv([["品番", "品名", "在庫数", "単価", "状態", "備考"], ...rows]), // 先頭の印が無いと、Excel が文字化けする
        type: "text/csv",
        open: true,
      });
    } catch (e) {
      setError(messageOf(e)); // 同じ名前のファイルを Excel で開いている、など
    }
  }

  return (
    <div className="app">
      <Header title="部品在庫" />

      <div className="filters">
        <input
          type="search"
          placeholder="品番か品名で探す"
          aria-label="品番か品名で探す"
          value={keyword}
          onChange={(e) => setKeyword(e.target.value)}
          data-testid="parts-keyword"
        />
        <select aria-label="状態" value={status} onChange={(e) => setStatus(e.target.value as PartStatus | "")} data-testid="parts-status">
          <option value="">すべての状態</option>
          {PartStatus.map((s) => (
            <option key={s} value={s}>
              {statusLabels[s]}
            </option>
          ))}
        </select>
        {items && <span className="count">{items.length} 件</span>}
        <button type="button" className="secondary" onClick={exportCsv} disabled={!items?.length} data-testid="parts-export">
          CSV で保存
        </button>
      </div>

      {error && (
        <p className="error" role="alert" data-testid="parts-error">
          {error}
        </p>
      )}

      <main>
        <table data-testid="parts-table">
          <thead>
            <tr>
              <th>品番</th>
              <th>品名</th>
              <th className="number">在庫数</th>
              <th className="number">単価</th>
              <th>状態</th>
              <th>備考</th>
            </tr>
          </thead>
          <tbody>
            {items?.map((p) => (
              <tr key={p.partNo} aria-selected={p.partNo === editing?.part.partNo}>
                <td>
                  <button type="button" className="link" onClick={() => select(p)}>
                    {p.partNo}
                  </button>
                </td>
                <td>{p.name}</td>
                <td className="number">{p.qty.toLocaleString()}</td>
                <td className="number">{yen(p.unitPrice)}</td>
                <td>
                  <span className={`status ${p.status}`}>{statusLabels[p.status]}</span>
                </td>
                <td className="note">{p.note}</td>
              </tr>
            ))}
            {items?.length === 0 && (
              <tr>
                <td colSpan={6} className="empty">
                  条件に合う部品がありません。キーワードか状態を変えてください。
                </td>
              </tr>
            )}
          </tbody>
        </table>

        {editing && (
          <EditPanel
            key={editing.part.partNo}
            part={editing.part}
            onSaved={(saved) => {
              setEditing((now) => (now === editing ? { part: saved } : now));
              setItems((list) => list?.map((p) => (p.partNo === saved.partNo ? saved : p)));
            }}
            onConflict={() => setReloads((n) => n + 1)}
            onClose={() => select()}
          />
        )}
      </main>
    </div>
  );
}
