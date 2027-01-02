# Cavo の公開

npm の `@ishibashi0112/cavo` 1 つを公開します。画面側の通信路（`client/src`）、C# の土台（`src/`）、手引き（`AGENTS.md` の Cavo の決まり、`docs/cavo/`、`.claude/skills/`）、見本（`sample/`）が同じ版で入ります。NuGet には出しません。

## 前もって

- npm にログインしておく（`npm whoami` で確かめる）。2 段階認証のワンタイムパスワードを聞かれたら入れる
- Mac と Linux では、テスト用のブラウザを入れておく（`pnpm install` の後に `pnpm --filter sample-web exec playwright install chromium`。Playwright の版が上がったときも）

## 手順

`csharp/` で行います。

1. `client/package.json` の `version` を上げる。C# の土台（`src/`）や手引きだけを直したときも上げる。`docs/cavo/changes.md` にその版の「できるようになったこと」と「アプリで直すこと」を書く（無いと `pnpm check` が止める）
2. `pnpm check` を通す
3. 中身を確かめる: `pnpm --filter @ishibashi0112/cavo pack --pack-destination artifacts`。tgz に `dist/`、`bin/`、`lib/`、`dotnet/`（`Cavo`、`Cavo.WinForms`、`Cavo.TypeGen`、`Directory.Build.props`）、`guide/`（`AGENTS.md`、`docs/cavo/`、`.claude/skills/`）、`sample/` が入り、C# の `bin`・`obj` と `*.settings.json` が入っていないこと
4. 公開する: `pnpm --filter @ishibashi0112/cavo publish`。main 以外のブランチから出すときは `--no-git-checks` を付ける
5. 確かめる: `npm view @ishibashi0112/cavo versions` に新しい版がある（公開の直後は数分かかることがある）
6. タグを付ける: `git tag cavo-v<版> && git push origin cavo-v<版>`

`dist/`、`dotnet/`、`guide/`、`sample/` は公開のたびに作り直すので、git には入れません（`prepack` が `scripts/build.mjs` を動かす）。

## 注意

- 名前にスコープ（`@ishibashi0112/`）を付けている。スコープ無しの `cavo` は、既存のパッケージ（case、save、nano など）と似すぎているとして npm が公開を断った（2027-01-01、403）。この検査は公開するときにだけ働くので、`npm view` で空いていても通るとは限らない
- スコープ付きの名前は既定で非公開になるので、`package.json` の `publishConfig.access` を `public` にしてある
- 公開した版は取り消せない（npm は 72 時間以内なら unpublish できるが、同じ版番号は二度と使えない）
- pnpm 11 は、公開から 24 時間たっていない版を入れようとしない（`minimumReleaseAge`）。公開した日に試すときは、アプリの `pnpm-workspace.yaml` に `minimumReleaseAgeExclude: ['@ishibashi0112/cavo']` を一時的に書く
