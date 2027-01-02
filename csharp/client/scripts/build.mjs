// npm に出す形を作る。どれも git には入れない。
//   dist/    画面側と自動テストの部品の JavaScript と型
//   dotnet/  C# の土台の写し（cavo sync がアプリの src/ に書き出す）
//   guide/   手引きの写し（cavo sync がアプリに書き出す）
//   sample/  見本のアプリの写し（手引きから読む。書き出さない）
import { execFileSync } from "node:child_process";
import { cpSync, mkdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { dirname, join, relative, resolve, sep } from "node:path";
import { fileURLToPath } from "node:url";
import { DOTNET_DIRS, DOTNET_FILES, GUIDE_DIRS, readRules } from "../lib/sync.mjs";
import { writeReference } from "./reference.mjs";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const repo = resolve(root, "..");

for (const dir of ["dist", "dotnet", "guide", "sample"]) rmSync(join(root, dir), { recursive: true, force: true });

for (const config of ["tsconfig.build.json", "tsconfig.build.test.json"]) {
  execFileSync(process.execPath, [join(root, "node_modules", "typescript", "bin", "tsc"), "-p", join(root, config)], { stdio: "inherit" });
}

for (const name of [...DOTNET_DIRS, ...DOTNET_FILES]) copy(join(repo, "src", name), join(root, "dotnet", name));
copy(join(repo, "sample"), join(root, "sample"));

writeReference();
for (const dir of GUIDE_DIRS) copy(join(repo, dir), join(root, "guide", dir));
const rules = readRules(readFileSync(join(repo, "AGENTS.md"), "utf8"));
if (!rules) throw new Error("AGENTS.md に cavo:begin と cavo:end の印がありません");
mkdirSync(join(root, "guide"), { recursive: true });
writeFileSync(join(root, "guide", "AGENTS.md"), `${rules}\n`);

console.log("dist/、dotnet/、guide/、sample/ を作りました。");

/**
 * ビルドの結果、入れたパッケージ、PC ごとの設定（接続文字列などが入る）は写さない
 * @param {string} from
 * @param {string} to
 */
function copy(from, to) {
  cpSync(from, to, {
    recursive: true,
    filter: (path) => {
      const names = relative(repo, path).split(sep);
      const file = names.at(-1) ?? "";
      return !names.some((n) => ["bin", "obj", "dist", "node_modules", ".vs", "test-results", "playwright-report"].includes(n)) && !file.endsWith(".user") && !file.endsWith(".settings.json");
    },
  });
}
