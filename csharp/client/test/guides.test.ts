import assert from "node:assert/strict";
import { existsSync, readdirSync, readFileSync } from "node:fs";
import { dirname, join, relative, resolve } from "node:path";
import { describe, test } from "node:test";
import { fileURLToPath } from "node:url";
import { GUIDE_DIRS, listFiles, readRules } from "../lib/sync.mjs";
import { csharpParts, screenParts, testParts } from "../scripts/reference.mjs";

// 手引き（AGENTS.md、docs/、.claude/skills/）がソースとずれたら、ここで落ちる。
// 中身が正しいかまでは調べられないので、土台を変えるときの手順は一番上の .claude/skills/change-cavo にある。

const repo = resolve(dirname(fileURLToPath(import.meta.url)), "..", "..");
const read = (path: string) => readFileSync(join(repo, path), "utf8").replaceAll("\r\n", "\n");
const rules = readRules(read("AGENTS.md")) ?? "";

/** アプリに書き出す手引き */
const shipped = GUIDE_DIRS.flatMap((dir) => listFiles(join(repo, dir))).map((path) => relative(repo, path).replaceAll("\\", "/"));
/** 人が書いた手引き。reference.md はソースから作るので除く */
const written = shipped.filter((path) => path !== "docs/cavo/reference.md");

describe("手引き", () => {
  test("リンクの先がある。アプリに書き出すものは、アプリにもあるものだけを指す", () => {
    for (const path of ["README.md", "RELEASING.md", "AGENTS.md", "docs/app.md", ...shipped]) {
      for (const [, target = ""] of read(path).matchAll(/\]\((?!https?:|#)([^)#\s]+)[^)]*\)/g)) {
        const file = relative(repo, resolve(repo, dirname(path), target)).replaceAll("\\", "/");
        assert.ok(existsSync(join(repo, file)), `${path} のリンク ${target} の先がありません`);
        if (shipped.includes(path)) assert.ok(shipped.includes(file) || file === "docs/app.md", `${path} のリンク ${target} は、アプリには書き出されません`);
      }
    }
  });

  test("文書とスキルは、どれも AGENTS.md の表から読める", () => {
    for (const path of shipped) assert.ok(rules.includes(`\`${path}\``), `${path} が AGENTS.md の「作業の前に読むもの」にありません`);
    for (const [, path = ""] of rules.matchAll(/`((?:docs\/cavo|\.claude\/skills)\/[^`*]+\.md)`/g)) assert.ok(shipped.includes(path), `AGENTS.md にある ${path} がありません`);
  });

  test("スキルは、名前がフォルダと同じで、すべて書き出される", () => {
    for (const name of readdirSync(join(repo, ".claude/skills"))) {
      assert.ok(GUIDE_DIRS.includes(`.claude/skills/${name}`), `${name} が lib/sync.mjs の GUIDE_DIRS にありません`);
      assert.match(read(`.claude/skills/${name}/SKILL.md`), new RegExp(`^---\nname: ${name}\ndescription: .+\n---\n`));
    }
  });

  test("土台の部品は、どれも手引きに使い方がある", () => {
    const text = written.map(read).join("\n");
    const names = [...[...screenParts(), ...testParts()].filter((p) => !p.isType), ...csharpParts("Cavo"), ...csharpParts("Cavo.WinForms")].map((p) => p.name);
    assert.ok(names.includes("confirmDialog") && names.includes("JsonSettings") && names.includes("WebViewBridgeOptions"), "ソースから部品を読めていません");
    const missing = names.filter((name) => !new RegExp(`\\b${name}\\b`).test(text));
    assert.deepEqual(missing, [], "使い方を docs/cavo/ に書くか、アプリから使わないものなら scripts/reference.mjs の INTERNAL に足してください");
  });

  test("例の import は、実際にあるものだけ", () => {
    const names: Record<string, Set<string>> = { "": new Set(screenParts().map((p) => p.name)), "/test": new Set(["expect", ...testParts().map((p) => p.name)]) };
    for (const path of ["README.md", ...shipped]) {
      for (const [, list = "", entry = ""] of read(path).matchAll(/import \{([^}]+)\} from "@ishibashi0112\/cavo(\/test)?"/g)) {
        for (const name of list.split(",").map((n) => n.replace("type ", "").trim())) assert.ok(names[entry]!.has(name), `${path} の例にある ${name} は @ishibashi0112/cavo${entry} にありません`);
      }
    }
  });

  test("今の版の「変わったこと」がある", () => {
    const { version } = JSON.parse(read("client/package.json")) as { version: string };
    assert.ok(read("docs/cavo/changes.md").includes(`\n## ${version}\n`), `docs/cavo/changes.md に ${version} がありません`);
    assert.ok(read("README.md").includes(`'@ishibashi0112/cavo': ${version}`), `README.md の「自分のアプリを始める」の版が ${version} ではありません`);
  });
});
