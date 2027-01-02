// 土台の部品の一覧 docs/cavo/reference.md を、ソースの説明（TypeScript の /** */ と C# の ///）から作る。pnpm check のたびに動く。
import { existsSync, readFileSync, writeFileSync } from "node:fs";
import { dirname, join, relative, resolve, sep } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import ts from "typescript";
import { listFiles } from "../lib/sync.mjs";

const repo = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..");
const output = join(repo, "docs", "cavo", "reference.md");

/** public でも、アプリから直接は使わない C# の型。ここに無い型は一覧に出る */
const INTERNAL = new Set([
  "ApiMethod", "ContractKind", "ContractException", "ContractType", "ContractProperty", // 契約を読む仕組み。Dispatcher と TypeGen が使う
  "BridgeErrorCodes", "BridgeException", // アプリが投げるのは BusinessException と StartupException
  "FileSaveApi", "IFileSaveApi", "SaveFileRequest", "SaveFileResponse", // 画面の saveFile と WebViewBridgeOptions.FileSave の中身
  "WindowPlacement", "WindowPlacements", // 窓の位置の記憶の中身
]);

/** docs/cavo/reference.md を書く。中身が同じなら触らない */
export function writeReference() {
  const text = reference();
  if (existsSync(output) && readFileSync(output, "utf8").replaceAll("\r\n", "\n") === text) return;
  writeFileSync(output, text);
  console.log(`${relative(repo, output)} を作り直しました。`);
}

export function reference() {
  return `# 土台の部品の一覧

Cavo にある部品と、引数・既定値の一覧です。Cavo のソースの説明から自動で作るので、入っている版と食い違いません。このファイルは手で直しません。
使い方と例は、[calls.md](calls.md)（画面から使うもの）、[testing.md](testing.md)（自動テスト）、[launch.md](launch.md)（窓と起動）、[contract.md](contract.md)（契約）にあります。

## 画面側（npm の \`@ishibashi0112/cavo\`）

\`\`\`ts
import { confirmDialog, saveFile, setUnsaved } from "@ishibashi0112/cavo";
\`\`\`
${screenParts().map((p) => p.text).join("")}
## 自動テスト（npm の \`@ishibashi0112/cavo/test\`）

\`playwright.config.ts\` と \`*.test.ts\` だけが使います。Playwright の \`expect\` も、ここから import できます。
${testParts().map((p) => p.text).join("")}
## C#（\`src/Cavo\`）

窓にも WebView2 にも頼らない部品です。\`*.Contract\` と \`*.Impl\` から使えます。
${csharpParts("Cavo").map((p) => p.text).join("")}
## C#（\`src/Cavo.WinForms\`）

窓の部品です。\`*.Host\` だけが使います。
${csharpParts("Cavo.WinForms").map((p) => p.text).join("")}`;
}

/** 画面側の部品 */
export const screenParts = () => exportedParts(join(repo, "client", "src"));

/** 自動テストの部品 */
export const testParts = () => exportedParts(join(repo, "client", "src", "test"));

/**
 * フォルダの index.ts が出しているもの。関数を先に、型を後に並べる
 * @param {string} src
 * @returns {{ name: string, isType: boolean, text: string }[]}
 */
function exportedParts(src) {
  /** @type {{ name: string, isType: boolean, text: string }[]} */
  const parts = [];
  for (const statement of parse(join(src, "index.ts")).statements) {
    if (!ts.isExportDeclaration(statement) || !statement.moduleSpecifier || !statement.exportClause || !ts.isNamedExports(statement.exportClause)) continue;
    if (!/** @type {ts.StringLiteral} */ (statement.moduleSpecifier).text.startsWith(".")) continue; // ほかのパッケージのもの
    const source = parse(join(src, /** @type {ts.StringLiteral} */ (statement.moduleSpecifier).text));
    for (const element of statement.exportClause.elements) {
      const name = element.name.text;
      const declaration = source.statements.find((s) => (ts.isVariableStatement(s) ? s.declarationList.declarations[0]?.name.getText(source) === name : "name" in s && /** @type {any} */ (s).name?.text === name));
      if (!declaration) throw new Error(`${source.fileName} に ${name} がありません`);
      parts.push({ name, isType: element.isTypeOnly, text: `\n### ${name}\n\n${describe(declaration, source)}` });
    }
  }
  return [...parts.filter((p) => !p.isType), ...parts.filter((p) => p.isType)];
}

/**
 * @param {ts.Statement} node
 * @param {ts.SourceFile} source
 */
function describe(node, source) {
  const comment = comments(node, source);
  const base = (ts.isInterfaceDeclaration(node) || ts.isClassDeclaration(node)) && node.heritageClauses?.flatMap((h) => h.types.map((t) => t.getText(source)));
  const intro = [comment && prose(comment), base && `${base.map(code).join("、")} の項目も使えます。`].filter(Boolean).map((t) => `${t}\n\n`).join("");
  if (ts.isFunctionDeclaration(node)) {
    const head = source.text.slice(/** @type {ts.Identifier} */ (node.name).getStart(source), /** @type {ts.Block} */ (node.body).getStart(source));
    return `${intro}\`\`\`ts\n${oneLine(head)}\n\`\`\`\n`;
  }
  if (ts.isVariableStatement(node)) return intro.replace(/\n$/, "");
  if (ts.isInterfaceDeclaration(node) || ts.isClassDeclaration(node)) {
    const rows = [...node.members]
      .filter((m) => !ts.isConstructorDeclaration(m) && m.name)
      .map((m) => `| ${code(oneLine(m.getText(source).replace(/^readonly /, "").replace(/;$/, "")))} | ${cell(comments(m, source))} |\n`);
    return `${intro}| 項目 | 説明 |\n|---|---|\n${rows.join("")}`;
  }
  return `${intro}\`\`\`ts\n${node.getText(source).replace(/^export /, "")}\n\`\`\`\n`;
}

/**
 * 宣言のすぐ上の説明。間に空行があるものは、ファイル全体の説明なので使わない
 * @param {ts.Node} node
 * @param {ts.SourceFile} source
 */
function comments(node, source) {
  const comment = ts.getJSDocCommentsAndTags(node).filter(ts.isJSDoc).at(-1);
  if (!comment || /\n\s*\n/.test(source.text.slice(comment.end, node.getStart(source)))) return "";
  return ts.getTextOfJSDocComment(comment.comment) ?? "";
}

/** @param {string} path */
function parse(path) {
  return ts.createSourceFile(path, readFileSync(path, "utf8").replaceAll("\r\n", "\n"), ts.ScriptTarget.Latest, true);
}

/**
 * src/<project> の public な型と、その public なメンバー。
 * 構文は解析せず、Cavo の字下げ（型は 4 文字、メンバーは 8 文字）と /// を頼りに読む
 * @param {string} project
 * @returns {{ name: string, text: string }[]}
 */
export function csharpParts(project) {
  /** @type {{ name: string, text: string }[]} */
  const parts = [];
  for (const file of listFiles(join(repo, "src", project)).filter((f) => f.endsWith(".cs") && !f.split(sep).includes("obj"))) {
    /** @type {string[]} */ let summary = [];
    /** @type {{ name: string, text: string, rows: string[], isInterface: boolean } | undefined} */ let current;
    for (const line of readFileSync(file, "utf8").split(/\r?\n/)) {
      const comment = line.match(/^\s*\/\/\/ ?(.*)$/);
      if (comment) {
        summary.push(comment[1] ?? "");
        continue;
      }
      if (/^\s*\[/.test(line)) continue; // 説明と宣言の間の属性
      const text = xmlText(summary.join("\n"));
      summary = [];
      const type = line.match(/^ {4}(?:public |internal )?(?:(?:static|sealed|abstract|partial) )*(class|interface|enum) (\w+)/);
      if (type) {
        current = undefined;
        if (!/^ {4}public /.test(line) || INTERNAL.has(/** @type {string} */ (type[2]))) continue;
        // 属性は、付けるときの名前（[BridgeApi]）で出す
        current = { name: /** @type {string} */ (type[2]).replace(/Attribute$/, ""), text, rows: [], isInterface: type[1] === "interface" };
        parts.push(current);
        continue;
      }
      if (!current) continue;
      const member = line.match(current.isInterface ? /^ {8}(\w.*)$/ : /^ {8}(?:public|protected)(?: (?:static|override|abstract|async))* (.*)$/);
      // 例外の型のコンストラクターのように、説明の無いメンバーは引数を見せるためだけに出す
      if (member) current.rows.push(`| ${code(signature(/** @type {string} */ (member[1])))} | ${cell(text)} |\n`);
    }
  }
  return parts.map((p) => {
    const { rows } = /** @type {{ rows: string[] }} */ (/** @type {unknown} */ (p));
    return { name: p.name, text: `\n### ${p.name}\n\n${p.text ? `${prose(p.text)}\n\n` : ""}${rows.length ? `| 書き方 | 説明 |\n|---|---|\n${rows.join("")}` : ""}` };
  });
}

/**
 * 宣言から中身を取る。プロパティは { get; set; } を取り、既定値は残す
 * @param {string} line
 */
function signature(line) {
  return line
    .replace(/ \{ get;(?: (?:private )?set;)? \}/, "")
    .replace(/(\)(?: where .*)?) (?:=>|:).*$/, "$1")
    .replace(/ where .*$/, "")
    .replace(/;$/, "")
    .trim();
}

/** 表の中で改行したい所。cell が <br> にする */
const BREAK = "\u0001";

/** @param {string} xml */
function xmlText(xml) {
  return xml
    .replace(/<see(?:also)? (?:cref|langword)="(?:[^"]*[.:])?([^".(]+)[^"]*" ?\/>/g, "$1")
    .replace(/<paramref name="([^"]+)" ?\/>/g, "$1")
    .replace(/<param name="([^"]+)">/g, `${BREAK}$1: `)
    .replace(/<[^>]+>/g, "")
    .replaceAll("&lt;", "<")
    .replaceAll("&gt;", ">")
    .replaceAll("&amp;", "&")
    .trim();
}

/**
 * 説明の文。ソースの改行は、ほとんどが文の切れ目なので残す。字下げした行（例のコード）はコードにする
 * @param {string} text
 */
function prose(text) {
  return text
    .trim()
    .split("\n")
    .map((line) => (/^ {2,}\S/.test(line) ? code(line.trim()) : line.trim().replaceAll("<", "&lt;")))
    .join("\n")
    .replace(/(^|\n)(?!- )([^\n]+)\n(?=[^\n-])/g, "$1$2<br>\n");
}

/** @param {string} text */
function cell(text) {
  return text.trim().replace(/\s*\n\s*/g, "").replaceAll("|", "\\|").replaceAll("<", "&lt;").replaceAll(BREAK, "<br>");
}

/** @param {string} text */
function code(text) {
  return `\`${text.replaceAll("|", "\\|")}\``;
}

/** @param {string} text */
function oneLine(text) {
  return text.replace(/\/\*\*[\s\S]*?\*\//g, "").replace(/\s*\n\s*/g, " ").trim();
}

if (import.meta.url === pathToFileURL(process.argv[1] ?? "").href) writeReference();
