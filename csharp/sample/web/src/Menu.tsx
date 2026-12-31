import { screens } from "./screens/index.ts";

/** 画面の名前が無いか、間違っているときに出す一覧。ブラウザで開発するときの入口にもなる */
export function Menu() {
  return (
    <div className="app">
      <h1>画面を選んでください</h1>
      <ul className="menu">
        {Object.entries(screens).map(([name, { title }]) => (
          <li key={name}>
            <a href={`?screen=${name}`}>{title}</a>
          </li>
        ))}
      </ul>
    </div>
  );
}
