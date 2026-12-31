import { useEffect, useState } from "react";
import { bridge } from "../bridge.ts";

/** 画面の見出しと、ログインしている人の名前 */
export function Header({ title }: { title: string }) {
  const [userName, setUserName] = useState("");

  useEffect(() => {
    bridge.session.get().then((s) => setUserName(s.userName), console.error);
  }, []);

  return (
    <header>
      <h1>{title}</h1>
      <span className="user" data-testid="header-user">
        {userName}
      </span>
    </header>
  );
}
