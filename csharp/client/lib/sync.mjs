// C# の土台を、npm の @ishibashi0112/cavo からアプリの src/ へ書き出す。Node.js の標準の部品だけで書く（使う側に依存を増やさない）。
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { dirname, join, relative, sep } from "node:path";

/** 土台が持つフォルダ。この中は、書き出すたびに npm の @ishibashi0112/cavo と同じ中身にそろえる（余分なファイルは消す） */
export const OWNED_DIRS = ["Cavo", "Cavo.WinForms", "Cavo.TypeGen"];

/** 土台が持つ、src/ の直下のファイル。README.md は書き出すときに作る */
export const OWNED_FILES = ["Directory.Build.props"];

/** ビルドの結果など、比べないもの */
const IGNORED = new Set(["bin", "obj", ".vs"]);

/**
 * 書き出すべきファイルの一覧。キーは src/ からの相対パス（区切りは /）、値は中身
 * @param {string} from 土台の C# のフォルダ（パッケージの dotnet/）
 * @param {string} version パッケージの版。README.md に書く
 * @returns {Map<string, Buffer>}
 */
export function expectedFiles(from, version) {
  /** @type {Map<string, Buffer>} */
  const files = new Map();
  for (const dir of OWNED_DIRS) {
    for (const file of listFiles(join(from, dir))) {
      files.set(toKey(relative(from, file)), readFileSync(file));
    }
  }
  for (const name of OWNED_FILES) {
    files.set(name, readFileSync(join(from, name)));
  }
  files.set("README.md", Buffer.from(readme(version)));
  return files;
}

/**
 * src/ を npm の @ishibashi0112/cavo と比べる。改行の違い（CRLF と LF）は同じとみなす
 * @param {Map<string, Buffer>} expected expectedFiles の結果
 * @param {string} to アプリの src/
 * @returns {{ changed: string[], missing: string[], extra: string[] }} どれも src/ からの相対パス
 */
export function compare(expected, to) {
  /** @type {string[]} */ const changed = [];
  /** @type {string[]} */ const missing = [];
  for (const [key, content] of expected) {
    const path = join(to, key);
    if (!existsSync(path)) missing.push(key);
    else if (!sameText(readFileSync(path), content)) changed.push(key);
  }
  const extra = ownedFilesIn(to).filter((key) => !expected.has(key));
  return { changed, missing, extra };
}

/**
 * src/ を npm の @ishibashi0112/cavo と同じにする。土台が持たないファイル（アプリが src/ に置いたもの）には触らない
 * @param {Map<string, Buffer>} expected expectedFiles の結果
 * @param {string} to アプリの src/
 * @returns {{ changed: string[], missing: string[], extra: string[] }} 書き直した・足した・消したファイル
 */
export function write(expected, to) {
  const diff = compare(expected, to);
  for (const key of [...diff.changed, ...diff.missing]) {
    const path = join(to, key);
    mkdirSync(dirname(path), { recursive: true });
    writeFileSync(path, /** @type {Buffer} */ (expected.get(key)));
  }
  for (const key of diff.extra) rmSync(join(to, key));
  return diff;
}

/**
 * src/ の中の、土台が持つ場所にあるファイル
 * @param {string} to
 * @returns {string[]}
 */
function ownedFilesIn(to) {
  const keys = [];
  for (const dir of OWNED_DIRS) {
    for (const file of listFiles(join(to, dir))) keys.push(toKey(relative(to, file)));
  }
  return keys;
}

/**
 * フォルダの中のファイルを、下のフォルダまで。bin と obj は見ない
 * @param {string} dir
 * @returns {string[]}
 */
function listFiles(dir) {
  if (!existsSync(dir)) return [];
  /** @type {string[]} */
  const files = [];
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    if (IGNORED.has(entry.name) || entry.name.endsWith(".user")) continue;
    const path = join(dir, entry.name);
    if (entry.isDirectory()) files.push(...listFiles(path));
    else if (entry.isFile()) files.push(path);
  }
  return files.sort();
}

/** @param {string} path */
function toKey(path) {
  return path.split(sep).join("/");
}

/**
 * Windows の git は取り出すときに改行を CRLF に変えることがあるので、改行の違いは無視する
 * @param {Buffer} a
 * @param {Buffer} b
 */
function sameText(a, b) {
  return a.equals(b) || lf(a) === lf(b);
}

/** @param {Buffer} buffer */
function lf(buffer) {
  return buffer.toString("utf8").replaceAll("\r\n", "\n");
}

/** @param {string} version */
function readme(version) {
  return `# Cavo の土台（C#）

このフォルダの Cavo、Cavo.WinForms、Cavo.TypeGen と Directory.Build.props は、npm の \`@ishibashi0112/cavo\` ${version} から書き出したものです。
**手で直さないでください。** \`pnpm cavo sync\` で上書きされ、\`pnpm cavo sync --check\` が違いを見つけて止めます。

- 新しい版にする: 画面と同じ版の \`@ishibashi0112/cavo\` を入れ（\`pnpm-workspace.yaml\` の \`catalog\`）、\`pnpm install\` の後に \`pnpm cavo sync\`
- 土台に足りない所があったら: アプリでは直さず、Cavo 本体に直しを頼む
`;
}
