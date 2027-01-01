#!/usr/bin/env node
// cavo のコマンド。今は C# の土台をアプリの src/ へ書き出す sync だけ。
import { existsSync, readFileSync, realpathSync } from "node:fs";
import { dirname, join, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";
import { compare, expectedFiles, write } from "../lib/sync.mjs";

const USAGE = `使い方:
  cavo sync           C# の土台（Cavo、Cavo.WinForms、Cavo.TypeGen）を src/ に書き出す
  cavo sync --check   src/ が入っている Cavo と同じか確かめる。違えば書き出さずに 1 で終わる
  cavo --version      版を出す

アプリの一番上のフォルダ（pnpm-workspace.yaml のある所）の src/ に書き出します。`;

const packageRoot = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const version = /** @type {{ version: string }} */ (JSON.parse(readFileSync(join(packageRoot, "package.json"), "utf8"))).version;

process.exitCode = main(process.argv.slice(2));

/** @param {string[]} args */
function main(args) {
  const [command, ...options] = args;
  if (command === "--version" || command === "-v") {
    console.log(version);
    return 0;
  }
  if (command !== "sync" || options.some((o) => o !== "--check")) {
    console.error(USAGE);
    return command === undefined || command === "--help" || command === "-h" ? 0 : 2;
  }

  const from = join(packageRoot, "dotnet");
  if (!realpathSync(packageRoot).split(sep).includes("node_modules")) {
    console.error("cavo sync は、npm から @ishibashi0112/cavo を入れたアプリで使います。Cavo 本体のリポジトリでは、src/ が土台の元なので書き出しません。");
    return 2;
  }
  if (!existsSync(from)) {
    console.error(`入っている Cavo ${version} に C# の土台がありません（${from}）。pnpm install をやり直してください。`);
    return 2;
  }

  const to = join(findAppRoot(process.cwd()), "src");
  const expected = expectedFiles(from, version);
  const shown = (/** @type {string} */ key) => `src/${key}`;

  if (options.includes("--check")) {
    const { changed, missing, extra } = compare(expected, to);
    if (changed.length + missing.length + extra.length === 0) {
      console.log(`src/ の C# の土台は Cavo ${version} と同じです。`);
      return 0;
    }
    console.error(`src/ の C# の土台が、入っている Cavo ${version} と違います。`);
    for (const key of changed) console.error(`  違う: ${shown(key)}`);
    for (const key of missing) console.error(`  無い: ${shown(key)}`);
    for (const key of extra) console.error(`  余分: ${shown(key)}`);
    console.error("pnpm cavo sync で書き直してください。土台を直したいときは、src/ ではなく Cavo 本体を直します。");
    return 1;
  }

  const { changed, missing, extra } = write(expected, to);
  const count = changed.length + missing.length + extra.length;
  console.log(count === 0 ? `src/ の C# の土台は Cavo ${version} と同じです。` : `src/ に Cavo ${version} の C# の土台を書き出しました（書き直し ${changed.length}、追加 ${missing.length}、削除 ${extra.length}）。`);
  return 0;
}

/**
 * アプリの一番上のフォルダ。pnpm-workspace.yaml のある所。無ければ今のフォルダ
 * @param {string} start
 */
function findAppRoot(start) {
  for (let dir = start; ; dir = dirname(dir)) {
    if (existsSync(join(dir, "pnpm-workspace.yaml"))) return dir;
    if (dirname(dir) === dir) return start;
  }
}
