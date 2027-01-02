import { errorField, isBusinessError, setUnsaved } from "@ishibashi0112/cavo";
import { useEffect, useState, type FormEvent } from "react";
import type { Part } from "../../bridge.generated.ts";
import { bridge } from "../../bridge.ts";

interface Props {
  part: Part;
  onSaved(part: Part): void;
  /** ほかの人が先に保存していた */
  onConflict(): void;
  onClose(): void;
}

export function EditPanel({ part, onSaved, onConflict, onClose }: Props) {
  const [qty, setQty] = useState(String(part.qty));
  const [note, setNote] = useState(part.note ?? "");
  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<{ message: string; field?: string }>();

  // 変更がある間は、窓を閉じる前と画面を移る前に確認が出る
  const changed = Number(qty) !== part.qty || note.trim() !== (part.note ?? "").trim();
  useEffect(() => {
    setUnsaved(changed);
    return () => setUnsaved(false);
  }, [changed]);

  async function save(e: FormEvent) {
    e.preventDefault();
    setSaving(true);
    setSaved(false);
    setError(undefined);
    try {
      onSaved(await bridge.parts.save({ partNo: part.partNo, qty: Number(qty), note, updatedAt: part.updatedAt }));
      setSaved(true);
    } catch (e) {
      // 入力の決まりは C# が確かめる。どの欄の問題かも一緒に返ってくる
      if (isBusinessError(e)) setError({ message: e.message, field: errorField(e) });
      else setError({ message: "保存できませんでした。もう一度試してください。" });
      if (errorField(e) === "updatedAt") onConflict();
    } finally {
      setSaving(false);
    }
  }

  const qtyError = error?.field === "qty" ? error.message : undefined;

  return (
    <form className="panel" onSubmit={save}>
      <h2>{part.name}</h2>
      <p className="sub">{part.partNo}</p>
      <p className="sub" data-testid="edit-updated">
        最終更新 {new Date(part.updatedAt).toLocaleString("ja-JP", { dateStyle: "short", timeStyle: "short" })} {part.updatedBy}
      </p>

      <label htmlFor="qty">在庫数</label>
      <input
        id="qty"
        type="number"
        required
        value={qty}
        onChange={(e) => setQty(e.target.value)}
        aria-invalid={qtyError !== undefined}
        aria-describedby={qtyError && "qty-error"}
        data-testid="edit-qty"
      />
      {qtyError && (
        <p id="qty-error" className="field-error" data-testid="edit-qty-error">
          {qtyError}
        </p>
      )}

      <label htmlFor="note">備考</label>
      <textarea id="note" rows={3} value={note} onChange={(e) => setNote(e.target.value)} data-testid="edit-note" />

      {error && !qtyError && (
        <p className="field-error" role="alert" data-testid="edit-error">
          {error.message}
        </p>
      )}

      <div className="actions">
        <button type="submit" disabled={saving} data-testid="edit-save">
          {saving ? "保存中…" : "保存する"}
        </button>
        <button type="button" className="secondary" onClick={onClose} data-testid="edit-close">
          閉じる
        </button>
        {saved && (
          <span className="saved" role="status" data-testid="edit-saved">
            保存しました
          </span>
        )}
      </div>
    </form>
  );
}
