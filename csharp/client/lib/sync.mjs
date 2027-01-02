// C# の土台と手引きを、npm の @ishibashi0112/cavo からアプリへ書き出す。Node.js の標準の部品だけで書く（使う側に依存を増やさない）。
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { dirname, join, relative, sep } from "node:path";

/** C# の土台のフォルダ。アプリの src/ に置く */
export const DOTNET_DIRS = ["Cavo", "Cavo.WinForms", "Cavo.TypeGen"];

/** C# の土台の、src/ の直下のファイル。src/README.md は書き出すときに作る */
export const DOTNET_FILES = ["Directory.Build.props"];

/** 手引きのフォルダ。Cavo 本体のリポジトリでもアプリでも同じ場所に置く */
export const GUIDE_DIRS = ["docs/cavo", ".claude/skills/cavo-add-screen", ".claude/skills/cavo-upgrade"];

/** 土台が持つフォルダ。この中は、書き出すたびに npm の @ishibashi0112/cavo と同じ中身にそろえる（余分なファイルは消す） */
const OWNED_DIRS = [...DOTNET_DIRS.map((dir) => `src/${dir}`), ...GUIDE_DIRS];

/** ビルドの結果など、比べないもの */
const IGNORED = new Set(["bin", "obj", ".vs"]);

const RULES_FILE = "AGENTS.md";

/** AGENTS.md の中の、Cavo の決まり。外側はアプリのもの */
const RULES = /<!-- cavo:begin\b[\s\S]*?<!-- cavo:end -->/;

/** AGENTS.md が無いアプリに作る、最初の中身 */
const NEW_RULES_FILE = `# AI が開発するときの決まり

<!-- このアプリだけの決まり（何のアプリか、確認済みの外部パッケージ、気をつけることなど）は、ここに書く -->

`;

/**
 * 書き出すもの
 * @typedef {{ files: Map<string, Buffer>, rules: string }} Expected files のキーはアプリの一番上からの相対パス（区切りは /）。rules は AGENTS.md の中の Cavo の決まり
 * @typedef {{ changed: string[], missing: string[], extra: string[] }} Diff どれもアプリの一番上からの相対パス
 */

/**
 * @param {string} packageRoot npm の @ishibashi0112/cavo のフォルダ。dotnet/ と guide/ がある
 * @param {string} version パッケージの版。src/README.md に書く
 * @returns {Expected}
 */
export function expectedFiles(packageRoot, version) {
  /** @type {Map<string, Buffer>} */
  const files = new Map();
  const dotnet = join(packageRoot, "dotnet");
  for (const file of [...DOTNET_DIRS.flatMap((dir) => listFiles(join(dotnet, dir))), ...DOTNET_FILES.map((name) => join(dotnet, name))]) {
    files.set(`src/${toKey(relative(dotnet, file))}`, readFileSync(file));
  }
  files.set("src/README.md", Buffer.from(readme(version)));
  const guide = join(packageRoot, "guide");
  for (const file of GUIDE_DIRS.flatMap((dir) => listFiles(join(guide, dir)))) {
    files.set(toKey(relative(guide, file)), readFileSync(file));
  }
  return { files, rules: readRules(readFileSync(join(guide, RULES_FILE), "utf8")) ?? "" };
}

/**
 * AGENTS.md から、Cavo の決まりの部分を取り出す。無ければ undefined
 * @param {string} text
 */
export function readRules(text) {
  return lf(text).match(RULES)?.[0];
}

/**
 * アプリを npm の @ishibashi0112/cavo と比べる。改行の違い（CRLF と LF）は同じとみなす
 * @param {Expected} expected expectedFiles の結果
 * @param {string} appRoot アプリの一番上のフォルダ
 * @returns {Diff}
 */
export function compare(expected, appRoot) {
  /** @type {Diff} */
  const diff = { changed: [], missing: [], extra: [] };
  for (const [key, content] of expected.files) {
    const path = join(appRoot, key);
    if (!existsSync(path)) diff.missing.push(key);
    else if (!sameText(readFileSync(path), content)) diff.changed.push(key);
  }
  const rulesPath = join(appRoot, RULES_FILE);
  if (!existsSync(rulesPath)) diff.missing.push(RULES_FILE);
  else if (readRules(readFileSync(rulesPath, "utf8")) !== expected.rules) diff.changed.push(RULES_FILE);

  for (const dir of OWNED_DIRS) {
    for (const file of listFiles(join(appRoot, dir))) {
      const key = toKey(relative(appRoot, file));
      if (!expected.files.has(key)) diff.extra.push(key);
    }
  }
  return diff;
}

/**
 * アプリを npm の @ishibashi0112/cavo と同じにする。土台が持たないファイルと、AGENTS.md のアプリの決まりには触らない
 * @param {Expected} expected expectedFiles の結果
 * @param {string} appRoot アプリの一番上のフォルダ
 * @returns {Diff} 書き直した・足した・消したファイル
 */
export function write(expected, appRoot) {
  const diff = compare(expected, appRoot);
  for (const key of [...diff.changed, ...diff.missing]) {
    const path = join(appRoot, key);
    const content = expected.files.get(key);
    if (content) {
      mkdirSync(dirname(path), { recursive: true });
      writeFileSync(path, content);
    } else {
      writeRules(path, expected.rules);
    }
  }
  for (const key of diff.extra) rmSync(join(appRoot, key));
  return diff;
}

/**
 * AGENTS.md の Cavo の決まりだけを入れ替える。印が無ければ最後に足す
 * @param {string} path
 * @param {string} rules
 */
function writeRules(path, rules) {
  if (!existsSync(path)) {
    writeFileSync(path, `${NEW_RULES_FILE}${rules}\n`);
    // Claude Code は CLAUDE.md から AGENTS.md を読む
    const claude = join(dirname(path), "CLAUDE.md");
    if (!existsSync(claude)) writeFileSync(claude, "@AGENTS.md\n");
    return;
  }
  const old = readFileSync(path, "utf8");
  const eol = old.includes("\r\n") ? "\r\n" : "\n";
  const block = rules.replaceAll("\n", eol);
  // 置き換えは関数で渡す。文字列だと、決まりの中の $ が特別な意味になる
  writeFileSync(path, RULES.test(old) ? old.replace(RULES, () => block) : `${old.trimEnd()}${eol}${eol}${block}${eol}`);
}

/**
 * フォルダの中のファイルを、下のフォルダまで。bin と obj は見ない
 * @param {string} dir
 * @returns {string[]}
 */
export function listFiles(dir) {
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
  return a.equals(b) || lf(a.toString("utf8")) === lf(b.toString("utf8"));
}

/** @param {string} text */
function lf(text) {
  return text.replaceAll("\r\n", "\n");
}

/** @param {string} version */
function readme(version) {
  return `# Cavo の土台（C#）

このフォルダの Cavo、Cavo.WinForms、Cavo.TypeGen と Directory.Build.props は、npm の \`@ishibashi0112/cavo\` ${version} から書き出したものです。
**手で直さないでください。** \`pnpm cavo sync\` で上書きされ、\`pnpm cavo sync --check\` が違いを見つけて止めます。

- 新しい版にする: \`.claude/skills/cavo-upgrade/SKILL.md\` の手順で行う。何が変わったかは \`docs/cavo/changes.md\`
- 土台に足りない所があったら: アプリでは直さず、Cavo 本体に直しを頼む
`;
}
