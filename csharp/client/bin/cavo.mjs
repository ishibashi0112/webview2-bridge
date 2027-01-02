#!/usr/bin/env node
// cavo のコマンド。C# の土台と手引きをアプリへ書き出す sync と、仕様とテストを照らし合わせる spec。
import { existsSync, readFileSync, realpathSync } from "node:fs";
import { dirname, join, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";
import { checkSpecs } from "../lib/spec.mjs";
import { compare, expectedFiles, write } from "../lib/sync.mjs";

const USAGE = `使い方:
  cavo sync           C# の土台（src/）と手引き（docs/cavo/、.claude/skills/cavo-*/、AGENTS.md の Cavo の決まり）を書き出す
  cavo sync --check   土台と手引きが、入っている Cavo と同じか確かめる。違えば書き出さずに 1 で終わる
  cavo spec [フォルダ]  仕様（spec.md）の 1 行ずつに、同じ名前のテストがあるか確かめる。無ければ 1 で終わる
  cavo --version      版を出す

アプリの一番上のフォルダ（pnpm-workspace.yaml のある所）に書き出し、その中を確かめます。`;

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
  if (command === "spec" && options.length <= 1 && !options[0]?.startsWith("-")) return spec(resolve(options[0] ?? findAppRoot(process.cwd())));
  if (command !== "sync" || options.some((o) => o !== "--check")) {
    console.error(USAGE);
    return command === undefined || command === "--help" || command === "-h" ? 0 : 2;
  }

  if (!realpathSync(packageRoot).split(sep).includes("node_modules")) {
    console.error("cavo sync は、npm から @ishibashi0112/cavo を入れたアプリで使います。Cavo 本体のリポジトリでは、src/ と docs/cavo/ が元なので書き出しません。");
    return 2;
  }
  if (!existsSync(join(packageRoot, "dotnet")) || !existsSync(join(packageRoot, "guide"))) {
    console.error(`入っている Cavo ${version} に C# の土台と手引きがありません（${packageRoot}）。pnpm install をやり直してください。`);
    return 2;
  }

  const appRoot = findAppRoot(process.cwd());
  const expected = expectedFiles(packageRoot, version);
  const same = `C# の土台と手引きは Cavo ${version} と同じです。`;

  if (options.includes("--check")) {
    const { changed, missing, extra } = compare(expected, appRoot);
    if (changed.length + missing.length + extra.length === 0) {
      console.log(same);
      return 0;
    }
    console.error(`C# の土台か手引きが、入っている Cavo ${version} と違います。`);
    for (const key of changed) console.error(`  違う: ${key}`);
    for (const key of missing) console.error(`  無い: ${key}`);
    for (const key of extra) console.error(`  余分: ${key}`);
    console.error("pnpm cavo sync で書き直してください。土台や手引きを直したいときは、Cavo 本体を直します。アプリだけの決まりは、AGENTS.md の cavo:begin より前に書きます。");
    return 1;
  }

  const { changed, missing, extra } = write(expected, appRoot);
  const count = changed.length + missing.length + extra.length;
  console.log(count === 0 ? same : `Cavo ${version} の C# の土台と手引きを書き出しました（書き直し ${changed.length}、追加 ${missing.length}、削除 ${extra.length}）。`);
  return 0;
}

/** @param {string} folder */
function spec(folder) {
  const { rules, byHand, problems } = checkSpecs(folder);
  if (problems.length > 0) {
    console.error(`仕様とテストが合っていません（${problems.length} 件）。書き方は docs/cavo/testing.md`);
    for (const problem of problems) console.error(`  ${problem}`);
    return 1;
  }
  if (rules.length === 0) console.log("仕様（spec.md）はまだありません。");
  else console.log(`仕様 ${rules.length} 件のうち、${rules.length - byHand.length} 件に同じ名前のテストがあります。`);
  for (const { id, text } of byHand) console.log(`  人が確かめる: ${id} ${text}`);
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
