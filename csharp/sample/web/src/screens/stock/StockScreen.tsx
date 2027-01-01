import { hasUnsaved } from "@ishibashi0112/cavo";
import { useEffect, useState } from "react";
import { PartStatus, type Part } from "../../bridge.generated.ts";
import { bridge } from "../../bridge.ts";
import { confirmDialog } from "../../shared/dialog.ts";
import { Header } from "../../shared/Header.tsx";
import { messageOf, yen } from "../../shared/text.ts";
import { EditPanel } from "./EditPanel.tsx";

const statusLabels: Record<PartStatus, string> = { InStock: "在庫あり", Low: "残りわずか", OutOfStock: "在庫切れ" };

export default function StockScreen() {
  const [keyword, setKeyword] = useState("");
  const [status, setStatus] = useState<PartStatus | "">("");
  const [items, setItems] = useState<Part[]>();
  const [selected, setSelected] = useState<Part>(); // 絞り込みで一覧から消えても、編集は続けられる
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
  }, [keyword, status]);

  /** 編集する部品を替える。省略すると編集を閉じる */
  async function select(part?: Part) {
    if (part?.partNo === selected?.partNo) return;
    if (hasUnsaved() && !(await confirmDialog("変更を保存していません。捨ててもよいですか？", "捨てる"))) return;
    setSelected(part);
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
              <tr key={p.partNo} aria-selected={p.partNo === selected?.partNo}>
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

        {selected && (
          <EditPanel
            key={selected.partNo}
            part={selected}
            onSaved={(saved) => {
              setSelected(saved);
              setItems((list) => list?.map((p) => (p.partNo === saved.partNo ? saved : p)));
            }}
            onClose={() => select()}
          />
        )}
      </main>
    </div>
  );
}
