/**
 * 通信路。生成された createBridge はこれだけを使う。
 * 戻り値は Promise と「購読をやめる関数」だけなので、React でも SolidJS でも素の JavaScript でも使える。
 */
export interface Transport {
  /** C# のメソッドを呼ぶ。method は "parts.search" の形。失敗は BridgeError */
  call(method: string, params?: unknown): Promise<unknown>;
  /** C# からの通知を購読する。event は "stocktakeProgress" の形 */
  on(event: string, handler: (payload: unknown) => void): () => void;
}

/** C# 側の BridgeErrorCodes と同じ番号 */
export const errorCodes = {
  invalidParams: -32602,
  methodNotFound: -32601,
  /** 通信の失敗や時間切れ。C# からは返らない */
  connection: -32603,
  serverError: -32000,
  business: -32010,
} as const;

export class BridgeError extends Error {
  readonly code: number;
  /** 結び付く入力欄（要求の JSON 名。"partNo" など） */
  readonly field: string | undefined;

  constructor(code: number, message: string, field?: string) {
    super(message);
    this.name = "BridgeError";
    this.code = code;
    this.field = field;
  }
}

/** 業務エラーか。true なら message をそのまま利用者に見せてよい */
export function isBusinessError(error: unknown): error is BridgeError {
  return error instanceof BridgeError && error.code === errorCodes.business;
}

/** 業務エラーが結び付く入力欄。無ければ undefined */
export function errorField(error: unknown): string | undefined {
  return isBusinessError(error) ? error.field : undefined;
}

/** C# の Dispatcher.ErrorJson の形 { code, message, data: { field } } を BridgeError にする。違う形なら undefined */
export function toBridgeError(value: unknown): BridgeError | undefined {
  if (typeof value !== "object" || value === null) return undefined;
  const { code, message, data } = value as { code?: unknown; message?: unknown; data?: { field?: unknown } | null };
  if (typeof code !== "number" || typeof message !== "string") return undefined;
  return new BridgeError(code, message, typeof data?.field === "string" ? data.field : undefined);
}

/** 通知の購読者。どの通信路も同じものを使う */
export class Listeners {
  private readonly handlers = new Map<string, Set<(payload: unknown) => void>>();

  add(event: string, handler: (payload: unknown) => void): () => void {
    const set = this.handlers.get(event) ?? new Set();
    this.handlers.set(event, set);
    set.add(handler);
    return () => set.delete(handler);
  }

  /** C# の Dispatcher.NotificationJson の形 { method: "event.<名前>", params } を配る */
  dispatch(message: unknown): void {
    const { method, params } = (message ?? {}) as { method?: unknown; params?: unknown };
    if (typeof method !== "string" || !method.startsWith("event.")) return;
    for (const handler of [...(this.handlers.get(method.slice("event.".length)) ?? [])]) {
      try {
        handler(params);
      } catch (error) {
        console.error(`${method} の処理でエラーが起きました`, error); // 1 つの失敗で他の購読者を止めない
      }
    }
  }
}
