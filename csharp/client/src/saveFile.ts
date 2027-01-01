import { BridgeError, errorCodes } from "./transport.ts";
import { callWebView2 } from "./webview2.ts";

export interface SaveFileRequest {
  /** 最初に出すファイル名（フォルダは含めない）。拡張子で「名前を付けて保存」の種類が決まる。ファイル名に使えない文字は _ になる */
  fileName: string;
  /** 中身。文字列は UTF-8 で書く（Excel で開く CSV は、先頭に "\uFEFF" を付ける） */
  content: Blob | ArrayBuffer | Uint8Array | string;
  /** ブラウザでダウンロードするときの種類（MIME）。既定は application/octet-stream */
  type?: string;
  /** 「名前を付けて保存」の題。既定は「名前を付けて保存」 */
  title?: string;
  /** exe で、書いた後に既定のアプリ（Excel など）で開く */
  open?: boolean;
}

export type SaveFileResult =
  /** exe で、選ばれた場所に書いた */
  | { status: "saved"; path: string }
  /** exe で、利用者が［キャンセル］した */
  | { status: "cancelled" }
  /** exe の外。ブラウザのダウンロードに渡した（保存先はブラウザが決める） */
  | { status: "downloaded"; fileName: string };

/**
 * 画面で作ったファイル（Excel・CSV など）を利用者の PC に保存する。
 * exe では C# が「名前を付けて保存」を出して書き、open なら既定のアプリで開く（WebViewBridgeOptions の FileSave で有効にする）。
 * exe の外（Web サーバー・画面だけのモック）では、ブラウザのダウンロードで保存する。
 * 書けなかったとき（同じ名前のファイルを Excel で開いている など）は、OS の文の業務エラー（isBusinessError）
 */
export async function saveFile(request: SaveFileRequest): Promise<SaveFileResult> {
  const bytes = await toBytes(request.content);
  const call = callWebView2("cavo.saveFile", {
    title: request.title ?? "",
    fileName: request.fileName,
    content: toBase64(bytes),
    open: request.open ?? false,
  });
  if (!call) {
    download(bytes, request.fileName, request.type ?? "application/octet-stream");
    return { status: "downloaded", fileName: request.fileName };
  }
  try {
    const { path } = (await call) as { path?: string }; // ［キャンセル］なら path が無い
    return typeof path === "string" ? { status: "saved", path } : { status: "cancelled" };
  } catch (error) {
    if (error instanceof BridgeError && error.code === errorCodes.methodNotFound) {
      throw new BridgeError(errorCodes.methodNotFound, "この exe ではファイルの保存を有効にしていません。WebViewBridgeOptions の FileSave を設定してください");
    }
    throw error;
  }
}

async function toBytes(content: SaveFileRequest["content"]): Promise<Uint8Array> {
  if (typeof content === "string") return new TextEncoder().encode(content);
  if (content instanceof Uint8Array) return content;
  if (content instanceof ArrayBuffer) return new Uint8Array(content);
  return new Uint8Array(await content.arrayBuffer());
}

function toBase64(bytes: Uint8Array): string {
  let text = "";
  const chunk = 0x8000; // 一度に渡しすぎると String.fromCharCode があふれる
  for (let i = 0; i < bytes.length; i += chunk) text += String.fromCharCode(...bytes.subarray(i, i + chunk));
  return btoa(text);
}

function download(bytes: Uint8Array, fileName: string, type: string): void {
  const url = URL.createObjectURL(new Blob([bytes.slice()], { type }));
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 60_000); // すぐ消すと、ダウンロードが始まる前に無くなることがある
}
