---
name: change-cavo
description: Cavo 本体（csharp/ の src、client、見本、手引き）を変えるときの手順。機能を足す・直すときに、ソースの説明、手引き（AGENTS.md、docs/cavo、スキル）、見本、版ごとの変わったことを同じ PR でそろえ、pnpm check と npm の中身で確かめる。Cavo の土台や手引きに触る作業では必ず使う。
---

# Cavo 本体を変える

Cavo は学習データに無いので、**手引きに書いていない機能は、使う側の AI には無いのと同じ**です。機能と手引きは、いつも同じ PR で変えます。

先に `csharp/AGENTS.md`、`csharp/docs/cavo/concept.md`、`csharp/README.md` を読みます。なぜ今の形なのかは `HANDOFF.md` §10 の Cavo の項にあります。

## 1. 入れるかどうかを決める

- どのアプリでも要るものだけを土台に入れる。1 つのアプリの都合なら、そのアプリに書く
- `concept.md` の「大事にしていること」と「Cavo がしないこと」に合うか。合わないなら、先に利用者に聞く
- 外部のパッケージを足す前に、利用者に確認する
- 使わない画面とアプリに影響しない形にする（画面側は import しなければ入らない、C# 側は設定しなければ動かない）

## 2. ソースに書く

- public な型とメンバーに `///`、画面側の export に `/** */` を付ける。`docs/cavo/reference.md` はここから作られる。初めて読む人に向けて、何をするもので、既定値は何かを書く
- アプリから直接使わない public な型は、`client/scripts/reference.mjs` の `INTERNAL` に足す
- テストを `tests/Cavo.Tests`（C#）か `client/test`（画面側とコマンド）に書く
- 見本（`sample/`）で使う。見本は npm にも入り、AI が書き方の手本として読む

## 3. 手引きを直す

| 変えたもの | 直す所 |
|---|---|
| 画面側の部品、エラー、通知、ダイアログ | `docs/cavo/calls.md` |
| 契約に使える型、生成するもの | `docs/cavo/contract.md` |
| exe の起動、窓、設定 | `docs/cavo/launch.md` |
| 自動テストの部品、`cavo spec` | `docs/cavo/testing.md` |
| 仮のデータ | `docs/cavo/mock.md` |
| 守る決まり、プロジェクトの構成、コマンド | `AGENTS.md` の `cavo:begin`〜`cavo:end` |
| 考え方、どこに書くか | `docs/cavo/concept.md` |
| 画面を足す手順 | `.claude/skills/cavo-add-screen/SKILL.md` |
| 新しい文書やスキル | `client/lib/sync.mjs` の `GUIDE_DIRS` と、`AGENTS.md` の表にも足す |

書き方の決まり

- 人向けと AI 向けに分けない。同じ文書を両方が読む
- アプリに書き出すものなので、アプリに無いファイルを指さない。見本のファイルは「見本の `web/src/style.css`」、アプリのプロジェクトは `*.Impl` のように書く
- 「何をするか」だけでなく、「なぜ」と「しないと何が起きるか」を短く添える。理由が分かると、AI も手引きに無い場面で正しく決められる
- `AGENTS.md` は毎回読まれるので短く保つ。詳しいことは `docs/cavo/` に書き、表から指す
- `csharp/` の中に、社内の事情や VB.NET のことを書かない

## 4. 版と記録

- `client/package.json` の版を上げる。まだ公開していない版（`npm view @ishibashi0112/cavo versions` に無い）に足すときは、そのままでよい
- `docs/cavo/changes.md` のその版に、「できるようになったこと」と「アプリで直すこと」を書く。アプリの持ち物（`*.Host`、`*.Contract.csproj`、`web/index.html`、`web/vite.config.ts` など）は `cavo sync` では変わらないので、写す所を具体的に書く
- `README.md` の「自分のアプリを始める」の版をそろえ、手順が変わっていれば直す
- 決めた理由を `HANDOFF.md` §10 の Cavo の項に足す

## 5. 確かめる

1. `csharp/` で `pnpm check` を通す。`docs/cavo/reference.md` と `docs/app.md` が作り直されるので、差分を読んでコミットする。手引きのリンク切れ、表に無い文書、使い方の無い部品、版の書き忘れは、ここで止まる
2. `sync` か生成の仕組みを変えたら、`pnpm --filter @ishibashi0112/cavo pack --pack-destination <一時フォルダ>` の tgz を、README の手順で作ったアプリに入れて、`pnpm cavo sync` と `pnpm check` を通す。`catalog` には `file:` を書けないので、`pnpm-workspace.yaml` に `overrides:` で `'@ishibashi0112/cavo': file:<tgz の場所>` と書く
3. 手引きの手順を変えたら、書いたとおりに自分で一度やってみる
4. Windows でしか確かめられないことは、PR と `HANDOFF.md` に「未確認」と書く

公開の手順は `csharp/RELEASING.md` です。npm への公開とタグは利用者が行います。
