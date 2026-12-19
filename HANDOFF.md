# HANDOFF: TNDrop v1.9 ガラスの改訂

更新: 2026-12-20 (改訂の実装の完了時)

## 結論と現在地

- 改訂の計画書 `docs/superpowers/plans/2026-12-20-tndrop-v1.9-glass-revision.md` は、Task 1〜5 と、途中で足した Task 3b まで済んだ。各タスクのレビュー、最終レビュー、最終レビューの修正と再レビューも済んでいる。
- 作業ツリー: ワークツリー `D:\TNDrop\.claude\worktrees\v1.9`、ブランチ `feat/1-glass-theme-hotkey`。最後のコミットは `66db16c`。**push していない** (最後に push したのは `a23e780`)。PR #3 (https://github.com/HTanoda/TNDrop/pull/3) は未更新。
- インストーラー `dist\TNDrop-Setup-1.9.0.exe` を `66db16c` から作り直した (build.ps1 の中のテスト 683 件すべて合格)。
- 次にやること: 利用者がインストーラーを入れて、手動確認 §38 (特に 38-27〜38-34) を行う。push と PR の更新は、利用者の指示があってから。

## 会話で決まったこと (文書にもある)

- 設計書 §3.6 を追加: フィルターのタブ (テキスト・リンク・画像・ファイル) も種類の色にする。選んでいるタブは一段濃い色。ガラスで検索欄・ヘッダーのアイコン・ピン留めの見出しが読めることをテストで確かめる。
- ダークのリンクと画像のカードの地は、ホバーのコントラストのため `#23332F` / `#392E25` に調整した (設計書の表も更新済み)。
- ガラスのアクセント (ピン留め・選択の枠 `#0A50C8`、シークレット `#7F28C0`) と検索欄の案内の文字 (`#5C5C62`) を濃くした。ガラスでは状態によってアイコンが 3:1 を割っていたため。
- テキストのスタックも、種類の色にしない。
- ダークで、選んでいる画像・ファイルのタブの件数バッジの数字は約 3.4〜3.9:1 のまま (次の版で直す)。

## 確かめたことと未確認のこと

- 確かめた: publish 版を 1 回起動し、ログに `Startup failed` が無く `hotkey: registered CtrlShiftX` があること。
- 未確認: 画面での見え方 (撮影できなかった)。手動確認 §38 は全部未実施。

## 注意

- **起動の確認は、インストーラーで入れた版で行う。** publish の exe を起動すると、TNDrop は自動起動の登録 (`HKCU\Software\Microsoft\Windows\CurrentVersion\Run\TNDrop`) をその exe のパスに書き換える。今回これが起きたので、インストール先のパスに戻し、利用者の TNDrop を起動し直した (~/.claude/failures/20261220-dev-build-launch-rewrote-autostart.md)。
- 実装者 (サブエージェント) にはアプリを起動させない。

## 最初に読むファイル

1. docs/superpowers/specs/2026-12-19-tndrop-v1.9-glass-theme-hotkey-design.md の §3
2. docs/manual-test-checklist.md の §38
