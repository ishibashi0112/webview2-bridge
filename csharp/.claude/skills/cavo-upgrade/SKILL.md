---
name: cavo-upgrade
description: Cavo（npm の @ishibashi0112/cavo）の版を上げるときの手順。版を変え、C# の土台と手引きを書き直し、版ごとの「アプリで直すこと」を済ませて確かめる。「Cavo を新しくして」「土台を最新に」と頼まれたとき、cavo sync --check が違いを知らせたときに使う。
---

# Cavo の版を上げる

画面側（npm）、C# の土台（`src/`）、手引き（`docs/cavo/` など）は、いつも同じ版です。版は `pnpm-workspace.yaml` の `catalog` の 1 か所で決まります。

## 1. 今の版と新しい版を調べる

- 今の版は `pnpm cavo --version`、新しい版は `npm view @ishibashi0112/cavo version`
- 作業の前に、コミットしていない変更が無いことと、`pnpm check` が通ることを確かめる。通らなければ、先にそれを人に伝える

## 2. 版を変えて、書き直す

1. `pnpm-workspace.yaml` の `catalog` の `'@ishibashi0112/cavo'` を新しい版にする
2. `pnpm install`
3. `pnpm cavo sync`。`src/`、`docs/cavo/`、`.claude/skills/cavo-*/`、`AGENTS.md` の Cavo の決まりが書き直される

公開から 24 時間たっていない版は、pnpm が入れません。急ぐときだけ `pnpm-workspace.yaml` に次を書き、1 日たったら消します。古い版もまだ 24 時間たっていなければ、両方を書きます。

```yaml
minimumReleaseAgeExclude:
  - '@ishibashi0112/cavo@<新しい版>'
```

## 3. アプリで直す

書き直された `docs/cavo/changes.md` を読み、元の版より新しい版の「アプリで直すこと」を、古い版のものから順に行います。
見本の今の書き方は `node_modules/@ishibashi0112/cavo/sample/` にあります。アプリが自分で書いていたものが土台に入ったときは、土台のものに替えて、自分で書いたものを消します。

## 4. 確かめる

1. `pnpm check` を通す
2. `pnpm dev` で主な画面を開いて操作する。`pnpm server` と `pnpm dev:http` でも同じ操作をする
3. `src/` と手引きも含めて、1 つの変更としてコミットする

## 5. 人に伝える

- できるようになったことと、アプリで変えた所
- Windows の exe で確かめてほしいこと（起動、窓、保存など、この版で変わった所）。確かめていないことは、そう書く
