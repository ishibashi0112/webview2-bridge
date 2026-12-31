import type { ComponentType } from "react";

interface Screen {
  title: string;
  load(): Promise<{ default: ComponentType }>;
}

/**
 * 画面の一覧。画面を足すときは、フォルダを作ってここに 1 行足す。
 * キーはメニューから渡される画面の名前（Sample.Host.exe stock ...）で、開いた画面のコードだけが読み込まれる。
 */
export const screens: Record<string, Screen> = {
  stock: { title: "部品在庫", load: () => import("./stock/StockScreen.tsx") },
  stocktake: { title: "棚卸", load: () => import("./stocktake/StocktakeScreen.tsx") },
};
