import { isBusinessError } from "proto-bridge-client";
import { useEffect, useState } from "react";
import { PartStatus, type Part } from "./bridge.generated.ts";
import { bridge } from "./bridge.ts";
import { EditPanel } from "./EditPanel.tsx";

const statusLabels: Record<PartStatus, string> = { InStock: "在庫あり", Low: "残りわずか", OutOfStock: "在庫切れ" };

export function App() {
  const [keyword, setKeyword] = useState("");
  const [status, setStatus] = useState<PartStatus | "">("");
  const [items, setItems] = useState<Part[]>();
  const [selectedNo, setSelectedNo] = useState<string>();
  const [error, setError] = useState<string>();
  const selected = items?.find((p) => p.partNo === selectedNo);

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

  return (
    <div className="app">
      <header>
        <h1>部品在庫</h1>
        <Stocktake onError={setError} />
      </header>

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
              <tr key={p.partNo} aria-selected={p.partNo === selectedNo}>
                <td>
                  <button type="button" className="link" onClick={() => setSelectedNo(p.partNo)}>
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
            onSaved={(saved) => setItems((list) => list?.map((p) => (p.partNo === saved.partNo ? saved : p)))}
            onClose={() => setSelectedNo(undefined)}
          />
        )}
      </main>
    </div>
  );
}

/** 棚卸。時間のかかる処理の進み具合を C# からの通知で受ける例 */
function Stocktake({ onError }: { onError(message: string | undefined): void }) {
  const [running, setRunning] = useState(false);
  const [percent, setPercent] = useState(0);
  const [result, setResult] = useState<string>();

  // 通知は表示にだけ使い、処理中かどうかは呼び出しの結果で決める
  // （Web サーバーでは、応答より後に届いた通知や、ほかの人の棚卸の通知も来るため）
  useEffect(() => bridge.on("stocktakeProgress", (p) => setPercent(p.percent)), []);

  async function start() {
    setRunning(true);
    setPercent(0);
    setResult(undefined);
    onError(undefined);
    try {
      const { count, totalAmount } = await bridge.parts.stocktake();
      setResult(`${count} 種類、合計 ${yen(totalAmount)}`);
    } catch (e) {
      onError(messageOf(e));
    } finally {
      setRunning(false);
    }
  }

  return (
    <div className="stocktake">
      {running && <progress max={100} value={percent} aria-label="棚卸の進み具合" data-testid="stocktake-progress" />}
      {result && <span data-testid="stocktake-result">{result}</span>}
      <button type="button" onClick={start} disabled={running} data-testid="stocktake-start">
        {running ? "棚卸中…" : "棚卸する"}
      </button>
    </div>
  );
}

function yen(value: number): string {
  return `${value.toLocaleString(undefined, { maximumFractionDigits: 2 })} 円`;
}

function messageOf(e: unknown): string {
  if (isBusinessError(e)) return e.message;
  console.error(e);
  return "処理できませんでした。もう一度試しても直らないときは、管理者に連絡してください。";
}
