import assert from "node:assert/strict";
import { execFileSync } from "node:child_process";
import { cpSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { afterEach, beforeEach, describe, test } from "node:test";
import { fileURLToPath } from "node:url";
import { compare, expectedFiles, write } from "../lib/sync.mjs";

const here = dirname(fileURLToPath(import.meta.url));

/** 土台の C# の代わり。パッケージの dotnet/ と同じ並び */
function makeSource(root: string) {
  const files: Record<string, string> = {
    "Cavo/Cavo.csproj": "<Project />\n",
    "Cavo/Dispatcher.cs": "class Dispatcher {}\n",
    "Cavo.WinForms/WebViewBridge.cs": "class WebViewBridge {}\n",
    "Cavo.TypeGen/Program.cs": "class Program {}\n",
    "Directory.Build.props": "<Project />\n",
  };
  for (const [key, text] of Object.entries(files)) put(join(root, key), text);
}

function put(path: string, text: string) {
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, text);
}

describe("sync", () => {
  let work: string;
  let from: string;
  let to: string;

  beforeEach(() => {
    work = mkdtempSync(join(tmpdir(), "cavo-sync-"));
    from = join(work, "dotnet");
    to = join(work, "app", "src");
    makeSource(from);
  });
  afterEach(() => rmSync(work, { recursive: true, force: true }));

  test("空の src/ に書き出すと、比べても違いが無い", () => {
    const expected = expectedFiles(from, "1.2.3");
    const result = write(expected, to);
    assert.equal(result.missing.length, 6); // 5 ファイル + README.md
    assert.deepEqual(compare(expected, to), { changed: [], missing: [], extra: [] });
    assert.match(readFileSync(join(to, "README.md"), "utf8"), /@ishibashi0112\/cavo` 1\.2\.3/);
  });

  test("直したファイル、消したファイル、余分なファイルを見つけ、書き出すと元に戻る", () => {
    const expected = expectedFiles(from, "1.2.3");
    write(expected, to);
    writeFileSync(join(to, "Cavo/Dispatcher.cs"), "// 手で直した\n");
    rmSync(join(to, "Cavo.WinForms/WebViewBridge.cs"));
    put(join(to, "Cavo/Old.cs"), "class Old {}\n");

    assert.deepEqual(compare(expected, to), {
      changed: ["Cavo/Dispatcher.cs"],
      missing: ["Cavo.WinForms/WebViewBridge.cs"],
      extra: ["Cavo/Old.cs"],
    });
    write(expected, to);
    assert.deepEqual(compare(expected, to), { changed: [], missing: [], extra: [] });
    assert.equal(existsSync(join(to, "Cavo/Old.cs")), false);
  });

  test("版が変わると README.md が違いになる", () => {
    write(expectedFiles(from, "1.2.3"), to);
    assert.deepEqual(compare(expectedFiles(from, "1.3.0"), to).changed, ["README.md"]);
  });

  test("改行が CRLF になっていても同じとみなす（Windows の git）", () => {
    const expected = expectedFiles(from, "1.2.3");
    write(expected, to);
    writeFileSync(join(to, "Cavo/Dispatcher.cs"), "class Dispatcher {}\r\n");
    assert.deepEqual(compare(expected, to).changed, []);
  });

  test("bin と obj、土台が持たない場所のファイルには触らない", () => {
    const expected = expectedFiles(from, "1.2.3");
    write(expected, to);
    put(join(to, "Cavo/bin/Debug/Cavo.dll"), "dll");
    put(join(to, "Cavo/obj/project.assets.json"), "{}");
    put(join(to, "MyLibrary/MyLibrary.csproj"), "<Project />\n");

    assert.deepEqual(compare(expected, to), { changed: [], missing: [], extra: [] });
    write(expected, to);
    assert.equal(existsSync(join(to, "Cavo/bin/Debug/Cavo.dll")), true);
    assert.equal(existsSync(join(to, "MyLibrary/MyLibrary.csproj")), true);
  });
});

describe("cavo コマンド", () => {
  let work: string;
  let app: string;
  let bin: string;

  /** npm から入れたのと同じ並び（node_modules/@ishibashi0112/cavo）に、このパッケージを置く */
  beforeEach(() => {
    work = mkdtempSync(join(tmpdir(), "cavo-cli-"));
    app = join(work, "app");
    const pkg = join(app, "node_modules", "@ishibashi0112", "cavo");
    mkdirSync(pkg, { recursive: true });
    for (const name of ["package.json", "bin", "lib"]) cpSync(join(here, "..", name), join(pkg, name), { recursive: true });
    makeSource(join(pkg, "dotnet"));
    put(join(app, "pnpm-workspace.yaml"), "packages:\n  - app/web\n");
    mkdirSync(join(app, "app", "web"), { recursive: true });
    bin = join(pkg, "bin", "cavo.mjs");
  });
  afterEach(() => rmSync(work, { recursive: true, force: true }));

  function run(args: string[], cwd = app): { code: number; out: string } {
    try {
      return { code: 0, out: execFileSync(process.execPath, [bin, ...args], { cwd, encoding: "utf8", stdio: "pipe" }) };
    } catch (e) {
      const error = e as { status: number; stdout: string; stderr: string };
      return { code: error.status, out: error.stdout + error.stderr };
    }
  }

  test("sync で src/ に書き出し、--check が通る。下のフォルダから動かしても一番上の src/ に書く", () => {
    assert.equal(run(["sync", "--check"]).code, 1);
    const synced = run(["sync"], join(app, "app", "web"));
    assert.equal(synced.code, 0, synced.out);
    assert.equal(existsSync(join(app, "src", "Cavo", "Dispatcher.cs")), true);
    assert.equal(run(["sync", "--check"]).code, 0);
  });

  test("--check は違うファイルを挙げて 1 で終わり、何も書かない", () => {
    run(["sync"]);
    writeFileSync(join(app, "src", "Cavo", "Dispatcher.cs"), "// 手で直した\n");
    const checked = run(["sync", "--check"]);
    assert.equal(checked.code, 1);
    assert.match(checked.out, /違う: src\/Cavo\/Dispatcher\.cs/);
    assert.equal(readFileSync(join(app, "src", "Cavo", "Dispatcher.cs"), "utf8"), "// 手で直した\n");
  });

  test("知らない引数は使い方を出して 2 で終わる", () => {
    const result = run(["sink"]);
    assert.equal(result.code, 2);
    assert.match(result.out, /使い方/);
  });

  test("Cavo 本体のリポジトリの中（node_modules の外）では書き出さない", () => {
    const outside = join(work, "cavo-repo", "client");
    cpSync(join(app, "node_modules", "@ishibashi0112", "cavo"), outside, { recursive: true });
    bin = join(outside, "bin", "cavo.mjs");
    const result = run(["sync"]);
    assert.equal(result.code, 2);
    assert.equal(existsSync(join(app, "src")), false);
  });
});

