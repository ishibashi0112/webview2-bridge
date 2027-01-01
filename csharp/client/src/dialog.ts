/**
 * 確認・知らせ・入力の小さなダイアログ。ブラウザ標準の <dialog> で窓の中に出すので、exe でもブラウザでも同じに見える。
 * React などに頼らないので、どの画面からも、画面の外の処理からも呼べる。
 * window.confirm・alert・prompt は、見出しにホスト名が出て、ボタンの文字も選べないので使わない。
 *
 *   if (!(await confirmDialog("確定すると元に戻せません。確定しますか？", { ok: "確定する" }))) return;
 *
 * 見た目は、最初に出すときに <style> で入れる。アプリの CSS で .cavo-dialog などを書けば上書きできる（強さを 0 にしてある）。
 * 続けて呼ぶと、前のダイアログが閉じてから次を出す。
 */

export type DialogTone = "info" | "warn" | "error" | "question";

export interface DialogOptions {
  /** 見出し。既定は画面の題（document.title）。空文字なら見出しを出さない */
  title?: string;
  /** 左の印。既定は、知らせが info、確認と入力が question */
  tone?: DialogTone;
}

export interface NoticeOptions extends DialogOptions {
  /** ボタンの文字。既定は「OK」 */
  ok?: string;
}

export interface ConfirmOptions extends DialogOptions {
  /** 進むボタンの文字。「OK」より、することを書く（「確定する」「捨てる」）。既定は「OK」 */
  ok?: string;
  /** 戻るボタンの文字。既定は「キャンセル」 */
  cancel?: string;
  /** 最初に選んでおくボタン。既定は cancel（Enter を続けて押しても進まない） */
  focus?: "ok" | "cancel";
}

export interface InputOptions extends DialogOptions {
  /** 最初に入れておく文字 */
  value?: string;
  /** 既定は「OK」 */
  ok?: string;
  /** 既定は「キャンセル」 */
  cancel?: string;
}

/** 知らせて、閉じるのを待つ */
export function noticeDialog(message: string, options: NoticeOptions = {}): Promise<void> {
  return enqueue(async () => {
    await show({ message, title: options.title, tone: options.tone ?? "info", ok: options.ok ?? "OK", focus: "ok" });
  });
}

/** 確かめてから進む。進むボタンを押したときだけ true。Esc と［キャンセル］は false */
export function confirmDialog(message: string, options: ConfirmOptions = {}): Promise<boolean> {
  return enqueue(async () => {
    const answer = await show({
      message,
      title: options.title,
      tone: options.tone ?? "question",
      ok: options.ok ?? "OK",
      cancel: options.cancel ?? "キャンセル",
      focus: options.focus ?? "cancel",
    });
    return answer.ok;
  });
}

/** 文字を入れてもらう。Esc と［キャンセル］は null */
export function inputDialog(message: string, options: InputOptions = {}): Promise<string | null> {
  return enqueue(async () => {
    const answer = await show({
      message,
      title: options.title,
      tone: options.tone ?? "question",
      ok: options.ok ?? "OK",
      cancel: options.cancel ?? "キャンセル",
      focus: "input",
      value: options.value ?? "",
    });
    return answer.ok ? answer.text : null;
  });
}

let queue: Promise<unknown> = Promise.resolve();

function enqueue<T>(open: () => Promise<T>): Promise<T> {
  const result = queue.then(open, open);
  queue = result.catch(() => undefined);
  return result;
}

interface Spec {
  message: string;
  title: string | undefined;
  tone: DialogTone;
  ok: string;
  cancel?: string;
  focus: "ok" | "cancel" | "input";
  value?: string;
}

const icons: Record<DialogTone, string> = { info: "i", warn: "!", error: "×", question: "?" };
let serial = 0;

function show(spec: Spec): Promise<{ ok: boolean; text: string }> {
  addStyle();
  const id = `cavo-dialog-${++serial}`;
  const dialog = element("dialog", "cavo-dialog", "dialog");
  const form = element("form", "cavo-dialog-form");
  form.method = "dialog"; // ボタンを押すと、その value を returnValue にして閉じる

  const title = spec.title ?? document.title;
  if (title) {
    const heading = element("div", "cavo-dialog-title");
    heading.id = `${id}-title`;
    heading.textContent = title;
    dialog.setAttribute("aria-labelledby", heading.id);
    form.append(heading);
  }

  const body = element("div", "cavo-dialog-body");
  const icon = element("span", `cavo-dialog-icon cavo-dialog-icon--${spec.tone}`);
  icon.textContent = icons[spec.tone];
  icon.setAttribute("aria-hidden", "true");
  const message = element("div", "cavo-dialog-message", "dialog-message");
  message.id = `${id}-message`;
  message.textContent = spec.message;
  dialog.setAttribute("aria-describedby", message.id);
  if (!title) dialog.setAttribute("aria-labelledby", message.id);
  body.append(icon, message);
  form.append(body);

  let input: HTMLInputElement | undefined;
  if (spec.value !== undefined) {
    input = element("input", "cavo-dialog-input", "dialog-input");
    input.value = spec.value;
    input.setAttribute("aria-labelledby", message.id);
    form.append(input);
  }

  const actions = element("div", "cavo-dialog-actions");
  const ok = button(spec.ok, "ok", "cavo-dialog-ok");
  actions.append(ok);
  // ［キャンセル］は見本の CSS の控えめなボタン（.secondary）と同じ見た目にする
  const cancel = spec.cancel === undefined ? undefined : button(spec.cancel, "cancel", "cavo-dialog-cancel secondary");
  if (cancel) actions.append(cancel);
  form.append(actions);
  dialog.append(form);
  document.body.append(dialog);

  return new Promise((resolve) => {
    dialog.addEventListener("close", () => {
      dialog.remove();
      resolve({ ok: dialog.returnValue === "ok", text: input?.value ?? "" });
    });
    dialog.returnValue = ""; // Esc で閉じたときは空のまま
    dialog.showModal();
    // showModal は先頭のボタンを選ぶので、最初に選ぶものへ移し直す
    if (spec.focus === "input" && input) {
      input.focus();
      input.select();
    } else {
      (spec.focus === "cancel" && cancel ? cancel : ok).focus();
    }
  });
}

function element<K extends keyof HTMLElementTagNameMap>(tag: K, className: string, testId?: string): HTMLElementTagNameMap[K] {
  const created = document.createElement(tag);
  created.className = className;
  if (testId) created.dataset["testid"] = testId;
  return created;
}

function button(label: string, value: string, className: string): HTMLButtonElement {
  const created = element("button", className, `dialog-${value}`);
  created.type = "submit";
  created.value = value;
  created.textContent = label;
  return created;
}

const styleId = "cavo-dialog-style";

/** 見た目。:where で強さを 0 にしてあるので、アプリの CSS が必ず勝つ。色は --cavo-dialog-* で変えられる */
const css = `
:where(.cavo-dialog) { padding: 0; min-width: 320px; max-width: min(560px, 92vw); color: var(--cavo-dialog-ink, #1c2b2d); background: var(--cavo-dialog-surface, #fff); border: 1px solid var(--cavo-dialog-border, #9fb0ae); border-radius: 6px; box-shadow: 0 12px 32px rgb(0 0 0 / 0.25); }
:where(.cavo-dialog)::backdrop { background: rgb(0 0 0 / 0.25); }
:where(.cavo-dialog-form) { display: grid; gap: 14px; margin: 0; padding: 0 0 14px; }
:where(.cavo-dialog-title) { padding: 8px 14px; font-weight: 700; background: var(--cavo-dialog-ground, #eef2f1); border-bottom: 1px solid var(--cavo-dialog-line, #d5dedc); }
:where(.cavo-dialog-body) { display: flex; gap: 12px; align-items: flex-start; padding: 0 18px; }
:where(.cavo-dialog-form > .cavo-dialog-body:first-child) { padding-top: 18px; }
:where(.cavo-dialog-message) { white-space: pre-wrap; line-height: 1.6; overflow-wrap: anywhere; max-height: 60vh; overflow: auto; }
:where(.cavo-dialog-icon) { flex: none; display: grid; place-items: center; width: 26px; height: 26px; border-radius: 50%; color: #fff; font-weight: 700; line-height: 1; }
:where(.cavo-dialog-icon--info, .cavo-dialog-icon--question) { background: var(--cavo-dialog-info, #1f6fb2); }
:where(.cavo-dialog-icon--warn) { background: var(--cavo-dialog-warn, #c27c0e); }
:where(.cavo-dialog-icon--error) { background: var(--cavo-dialog-error, #b3261e); }
:where(.cavo-dialog-input) { margin: 0 18px; font: inherit; }
:where(.cavo-dialog-actions) { display: flex; justify-content: flex-end; gap: 8px; padding: 0 14px; }
:where(.cavo-dialog-actions button) { min-width: 84px; }
:where(.cavo-dialog-actions button:focus-visible, .cavo-dialog-actions button:focus) { outline: 2px solid var(--cavo-dialog-info, #1f6fb2); outline-offset: 2px; }
`;

function addStyle(): void {
  if (document.getElementById(styleId)) return;
  const style = document.createElement("style");
  style.id = styleId;
  style.textContent = css;
  document.head.prepend(style); // アプリの CSS より前に置く
}
