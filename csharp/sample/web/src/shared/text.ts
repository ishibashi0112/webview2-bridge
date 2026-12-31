import { isBusinessError } from "proto-bridge-client";

export function yen(value: number): string {
  return `${value.toLocaleString(undefined, { maximumFractionDigits: 2 })} 円`;
}

export function messageOf(e: unknown): string {
  if (isBusinessError(e)) return e.message;
  console.error(e);
  return "処理できませんでした。もう一度試しても直らないときは、管理者に連絡してください。";
}
