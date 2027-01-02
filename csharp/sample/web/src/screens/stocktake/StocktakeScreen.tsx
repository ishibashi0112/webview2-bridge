import { useEffect, useState } from "react";
import { bridge } from "../../bridge.ts";
import { Header } from "../../shared/Header.tsx";
import { messageOf, yen } from "../../shared/text.ts";

/** 全部品を数えて、在庫金額の合計を出す。時間のかかる処理の進み具合を、C# からの通知で受ける見本 */
export default function StocktakeScreen() {
  const [running, setRunning] = useState(false);
  const [percent, setPercent] = useState(0);
  const [result, setResult] = useState<string>();
  const [error, setError] = useState<string>();

  // 通知は表示にだけ使い、処理中かどうかは呼び出しの結果で決める
  // （Web サーバーでは、応答より後に届いた通知や、ほかの人の棚卸の通知も来るため）
  useEffect(() => bridge.on("stocktakeProgress", (p) => setPercent(p.percent)), []);

  async function start() {
    setRunning(true);
    setPercent(0);
    setResult(undefined);
    setError(undefined);
    try {
      const { count, totalAmount } = await bridge.stocktake.run();
      setResult(`${count} 種類、合計 ${yen(totalAmount)}`);
    } catch (e) {
      setError(messageOf(e));
    } finally {
      setRunning(false);
    }
  }

  return (
    <div className="app">
      <Header title="棚卸" />
      <p>全部品の在庫数を数えて、在庫金額の合計を出します。</p>
      {error && (
        <p className="error" role="alert" data-testid="stocktake-error">
          {error}
        </p>
      )}
      <div className="stocktake">
        <button type="button" onClick={start} disabled={running} data-testid="stocktake-start">
          {running ? "棚卸中…" : "棚卸する"}
        </button>
        {running && <progress max={100} value={percent} aria-label="棚卸の進み具合" data-testid="stocktake-progress" />}
        {result && <span data-testid="stocktake-result">{result}</span>}
      </div>
    </div>
  );
}
