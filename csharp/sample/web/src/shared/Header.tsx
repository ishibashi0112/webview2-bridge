import { useEffect, useState } from "react";
import { bridge } from "../bridge.ts";

/** 画面の見出しと、操作している人の名前 */
export function Header({ title }: { title: string }) {
  const [userName, setUserName] = useState("");

  useEffect(() => {
    bridge.session.get().then((s) => setUserName(s.userName), console.error);
  }, []);

  return (
    <header>
      <h1>{title}</h1>
      <nav>
        <span className="user" data-testid="header-user">
          {userName}
        </span>
        <a href="?">画面の一覧</a>
      </nav>
    </header>
  );
}
