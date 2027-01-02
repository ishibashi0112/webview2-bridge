import { BridgeError, errorCodes, Listeners, type Transport } from "./transport.ts";

/** 画面へ通知を送る関数。モックの中から進捗などを流すのに使う */
export type MockEmit<Events> = <K extends keyof Events & string>(event: K, payload: Events[K]) => void;

type Method = (...args: never[]) => Promise<unknown>;

/** 生成された BridgeApi と同じ形で、async を付けずに値を返してもよいもの */
export type MockApi<Api> = {
  [Name in keyof Api]: {
    [M in keyof Api[Name]]: Api[Name][M] extends (...args: infer A) => Promise<infer R> ? (...args: A) => R | Promise<R> : never;
  };
};

export interface MockOptions {
  /** 応答までの待ち時間。読み込み中の表示を確かめられるよう、既定で少し待つ */
  delayMs?: number;
}

/**
 * C# なしで画面だけを動かす通信路。例:
 *   mockTransport<BridgeApi, BridgeEvents>((emit) => ({ parts: { search: () => ({ items: [] }), ... } }))
 */
export function mockTransport<Api, Events>(
  create: (emit: MockEmit<Events>) => MockApi<Api>,
  { delayMs = 100 }: MockOptions = {},
): Transport {
  const listeners = new Listeners();
  const api = create((event, payload) => listeners.dispatch({ method: `event.${event}`, params: copy(payload) })) as unknown as Record<
    string,
    Record<string, Method>
  >;
  return {
    async call(method, params) {
      const [name = "", action = ""] = method.split(".");
      const handler = api[name]?.[action];
      if (!handler) throw new BridgeError(errorCodes.methodNotFound, `モックがありません: ${method}`);
      await new Promise((resolve) => setTimeout(resolve, delayMs));
      try {
        return copy(await handler(copy(params) as never));
      } finally {
        if (await holdForTest(method)) throw new BridgeError(errorCodes.connection, "サーバーに接続できません");
      }
    },
    on: (event, handler) => listeners.add(event, handler),
  };
}

/** C# の throw new BusinessException(message, field) と同じエラー */
export function businessError(message: string, field?: string): BridgeError {
  return new BridgeError(errorCodes.business, message, field);
}

/** 自動テスト（@ishibashi0112/cavo/test の app.hold）が、応答を止めるための口。テストでないときは何もしない。true なら応答が届かなかったことにする */
async function holdForTest(method: string): Promise<boolean> {
  const hold = (globalThis as { __cavoTestHold?: (method: string) => Promise<boolean> }).__cavoTestHold;
  return hold ? hold(method) : false;
}

/** 本物と同じく JSON を通す。画面とモックが同じオブジェクトを共有して、本番だけ違う動きになるのを防ぐ */
function copy(value: unknown): unknown {
  return value === undefined ? undefined : JSON.parse(JSON.stringify(value));
}
