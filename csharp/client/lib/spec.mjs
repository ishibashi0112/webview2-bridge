// 仕様（spec.md）の 1 行ずつに、同じ名前のテストがあるかを確かめる。Node.js の標準の部品だけで書く（使う側に依存を増やさない）。
import { readdirSync, readFileSync } from "node:fs";
import { join, relative, sep } from "node:path";

const IGNORED = new Set(["node_modules", "bin", "obj", "dist", ".git", ".vs"]);

/** 仕様の 1 行: 「- STOCK-01 在庫数は 0 以上」 */
const RULE = /^[-*] +([A-Z][A-Z0-9]*-\d+)[ 　]+(.+?)\s*$/;

/** 自動で確かめられない決まりの印 */
const BY_HAND = /（人が確かめる[^（）]*）$/;

/** 仕様の番号の形で始まる文字列 */
const NAME = /(["'`])([A-Z][A-Z0-9]*-\d+)[ 　]+((?:\\.|(?!\1)[^\\\n])+)\1/g;

/** テストの名前の前にあるもの。これが無い文字列は、品番など、たまたま番号と同じ形のもの */
const BEFORE_NAME = /(?:\b(?:test|it|describe)(?:\.\w+)*\(|\bDisplayName\s*=)\s*$/;

/**
 * @typedef {{ id: string, text: string, place: string }} Rule text は番号を除いた文、place は「ファイル:行」
 * @typedef {{ rules: Rule[], byHand: Rule[], problems: string[] }} SpecResult byHand は人が確かめる決まり
 */

/**
 * folder の中の spec.md と、テスト（*.test.ts、*.test.tsx、名前が .Tests で終わるフォルダの *.cs）を照らし合わせる
 * @param {string} folder
 * @returns {SpecResult}
 */
export function checkSpecs(folder) {
  const files = listFiles(folder);
  const shown = (/** @type {string} */ path) => relative(folder, path).split(sep).join("/");
  /** @type {string[]} */ const problems = [];

  /** @type {Map<string, Rule>} */
  const rules = new Map();
  for (const path of files.filter((f) => f.split(sep).at(-1) === "spec.md")) {
    for (const [i, line] of readFileSync(path, "utf8").split(/\r?\n/).entries()) {
      if (!/^[-*] /.test(line)) continue;
      const place = `${shown(path)}:${i + 1}`;
      const [, id, text] = line.match(RULE) ?? [];
      const same = id && rules.get(id);
      if (!id || !text) problems.push(`${place} 番号がありません。「- STOCK-01 決まりの文」の形で書いてください: ${line}`);
      else if (same) problems.push(`${place} 番号 ${id} は ${same.place} でも使っています`);
      else rules.set(id, { id, text, place });
    }
  }

  /** @type {Set<string>} */ const tested = new Set();
  /** @type {Map<string, string>} */ const stopped = new Map();
  for (const path of files.filter((f) => /\.test\.tsx?$/.test(f) || (f.endsWith(".cs") && /\.Tests[\\/]/.test(f)))) {
    const code = withoutComments(readFileSync(path, "utf8"));
    for (const match of code.matchAll(NAME)) {
      const [, , id = "", raw = ""] = match;
      if (!BEFORE_NAME.test(code.slice(0, match.index))) continue;
      const text = raw.replace(/\\(.)/g, "$1").trim();
      const place = `${shown(path)}:${code.slice(0, match.index).split("\n").length}`;
      const rule = rules.get(id);
      if (!rule) problems.push(`${place} 仕様に無い番号です: ${id} ${text}`);
      else if (rule.text.replace(BY_HAND, "") !== text) problems.push(`${place} 仕様と文が違います。仕様が変わったのなら、テストの中身も見直してください\n      仕様  : ${id} ${rule.text}\n      テスト: ${id} ${text}`);
      else if (isStopped(code, match.index, match.index + match[0].length)) stopped.set(id, place);
      else tested.add(id);
    }
  }

  const all = [...rules.values()];
  for (const { id, text, place } of all) {
    if (tested.has(id) || BY_HAND.test(text) || problems.some((p) => p.includes(`テスト: ${id} `))) continue;
    const at = stopped.get(id);
    problems.push(at ? `${at} テストが止めてあります（skip）: ${id} ${text}` : `${place} テストがありません: ${id} ${text}`);
  }
  return { rules: all, byHand: all.filter((r) => BY_HAND.test(r.text) && !tested.has(r.id)), problems };
}

/**
 * test.skip("…") や test.fixme("…")、C# の [Fact(Skip = "…")] で止めてあるか
 * @param {string} code
 * @param {number} start 名前の始まり
 * @param {number} end 名前の終わり
 */
function isStopped(code, start, end) {
  if (/\.(?:skip|fixme)\(\s*$/.test(code.slice(0, start))) return true;
  const attribute = (code.slice(0, start).match(/\[[^\]\n]*$/)?.[0] ?? "") + (code.slice(end).match(/^[^\]\n]*\]/)?.[0] ?? "");
  return /\bSkip\s*=/.test(attribute);
}

/**
 * コメントにしたテストを数えないため。行の番号が変わらないよう、改行は残す
 * @param {string} code
 */
function withoutComments(code) {
  return code.replace(/\r/g, "").replace(/(["'`])(?:\\.|(?!\1)[^\\\n])*\1|\/\*[\s\S]*?\*\/|\/\/[^\n]*/g, (found) => (/^["'`]/.test(found) ? found : found.replace(/[^\n]/g, "")));
}

/**
 * @param {string} dir
 * @returns {string[]}
 */
function listFiles(dir) {
  return readdirSync(dir, { withFileTypes: true })
    .filter((entry) => !IGNORED.has(entry.name))
    .sort((a, b) => (a.name < b.name ? -1 : 1))
    .flatMap((entry) => (entry.isDirectory() ? listFiles(join(dir, entry.name)) : entry.isFile() ? [join(dir, entry.name)] : []));
}
