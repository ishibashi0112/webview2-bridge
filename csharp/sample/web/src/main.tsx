import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { Menu } from "./Menu.tsx";
import { screens } from "./screens/index.ts";
import "./style.css";

// 開く画面は URL の ?screen= で決まる。exe ではメニューから渡された名前が入る
const name = new URLSearchParams(location.search).get("screen") ?? "";
const screen = Object.hasOwn(screens, name) ? screens[name] : undefined;
const View = screen ? (await screen.load()).default : Menu;

document.title = screen?.title ?? "在庫管理"; // exe では窓のタイトルにもなる

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <View />
  </StrictMode>,
);
