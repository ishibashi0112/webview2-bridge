// npm に出す形を作る。dist/ に画面側の JavaScript と型、dotnet/ に C# の土台の写しを置く（どちらも git には入れない）。
import { execFileSync } from "node:child_process";
import { cpSync, rmSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";
import { OWNED_DIRS, OWNED_FILES } from "../lib/sync.mjs";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const src = resolve(root, "..", "src");
const dotnet = join(root, "dotnet");

rmSync(join(root, "dist"), { recursive: true, force: true });
rmSync(dotnet, { recursive: true, force: true });

execFileSync(process.execPath, [join(root, "node_modules", "typescript", "bin", "tsc"), "-p", join(root, "tsconfig.build.json")], { stdio: "inherit" });

const skip = (/** @type {string} */ path) => !/[\\/](bin|obj|\.vs)([\\/]|$)/.test(path.slice(src.length)) && !path.endsWith(".user");
for (const dir of OWNED_DIRS) cpSync(join(src, dir), join(dotnet, dir), { recursive: true, filter: skip });
for (const file of OWNED_FILES) cpSync(join(src, file), join(dotnet, file));

console.log("dist/ と dotnet/ を作りました。");
