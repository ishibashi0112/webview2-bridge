import { findWebView2 } from "./webview2.ts";

let unsaved = false;

/**
 * 保存していない変更があるかを伝える。true の間は、窓を閉じる前と、別の画面へ移る前に確認が出る。
 * 画面に 1 つの印なので、画面の中で変更の有無をまとめてから渡す。
 */
export function setUnsaved(value: boolean): void {
  if (value === unsaved) return;
  unsaved = value;
  // 画面の移動と再読込、ブラウザのタブを閉じる操作は、ブラウザ標準の確認に任せる
  if (value) addEventListener("beforeunload", confirmLeave);
  else removeEventListener("beforeunload", confirmLeave);
  // exe の窓を閉じるときは beforeunload が起きないので、窓にも伝える（WebViewBridge.HasUnsavedChanges）
  findWebView2()?.postMessage(value ? "cavo:unsaved" : "cavo:saved");
}

/** 保存していない変更があるか。画面の中で入力欄を閉じる前などに使う */
export function hasUnsaved(): boolean {
  return unsaved;
}

function confirmLeave(event: Event): void {
  event.preventDefault();
}
