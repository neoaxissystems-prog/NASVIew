<h1 align="center"><img src="docs/icon.png" width="42" alt=""> NASVIew</h1>

<p align="center">写真も、漫画も、PDFも。フォルダーや書庫からすぐに閲覧。</p>

[![Preview](https://img.shields.io/badge/Preview-0.36.0--oss.1-7535ca)](https://github.com/neoaxissystems-prog/NASVIew/releases/tag/v0.36.0-oss.1) ![Windows x64](https://img.shields.io/badge/Windows-x64-2368af) [![Downloads](https://img.shields.io/github/downloads/neoaxissystems-prog/NASVIew/total)](https://github.com/neoaxissystems-prog/NASVIew/releases) [![GPL v3](https://img.shields.io/badge/license-GPL--3.0--only-6741a5)](LICENSE)

**[English](README.en.md)**

[使い方](docs/guide.md) · [ショートカット](docs/shortcuts.md) · [FAQ](docs/faq.md) · [更新履歴](CHANGELOG.md)

## ダウンロード

Windows x64 · .NET Framework 4.8 · 日本語・英語

> **未署名のプレビュー版です。** Windows が警告を表示したり起動を止めたりする場合があります。展開前に[公開ページ](https://github.com/neoaxissystems-prog/NASVIew/releases/tag/v0.36.0-oss.1)の SHA-256 と照合してください。保護機能は無効にしないでください。

| 種類 | 展開後の操作 |
| --- | --- |
| [通常版](https://github.com/neoaxissystems-prog/NASVIew/releases/download/v0.36.0-oss.1/NASVIew-0.36.0-oss.1-x64.zip) | NASVIew-Setup.exe を実行。更新時は先に本体を終了します。 |
| [ポータブル版](https://github.com/neoaxissystems-prog/NASVIew/releases/download/v0.36.0-oss.1/NASVIew-0.36.0-oss.1-portable.zip) | 書き込み可能な場所で NASVIew.portable を残し、NASVIew.exe を実行。 |

<p align="center"><a href="viewer-ja.png"><img src="viewer-ja.png" width="640" alt="NASVIewで子猫とナスの写真を表示。下部に6枚のサムネイル"></a></p>

_画面例の写真はAIで生成しました。_

## 最初の1分

1. 画像・書庫・PDFをウィンドウにドロップします。フォルダーを選ぶときは **Ctrl+F**。
2. **← / →** で画像を送ります。画面の下端にポインターを移すと、上の写真のようにサムネイルが並びます。**Tab** で一覧を開けます。
3. **0** は画面にフィット、**1** は等倍です。縮小中は見たい場所を左長押しすると、離すまで等倍になります。

## 閲覧と整理

- **写真を選ぶ**　一覧で複数選択し、星評価や一括変換ができます。重複画像と似た写真も探せます。
- **漫画を読む**　見開き、右開き、縦に続けて読む表示に対応。フォルダーの検索階層や書庫を含めるかも選べます。
- **あとで見る**　F でお気に入りに登録。グループで整理し、F5 でスライドショーを始められます。

## 対応形式

| 種類 | 対応内容 |
|---|---|
| 画像 | JPEG、PNG、BMP、GIF、TIFF、ICO、一部のPSD |
| Windowsのコーデックに依存 | WebP、HEIC、AVIF、JXL、カメラRAWなど。アニメーションAVIFは一部対応 |
| 書庫 | 通常のZIP・CBZは内蔵対応。RAR・CBR・7Z・暗号化ZIPには別途 [7-Zip x64](https://www.7-zip.org/) が必要 |
| PDF | ページ送り、一覧、拡大。本文検索・編集・パスワード入力には非対応 |

## プライバシーと利用条件

画像の検索と閲覧はPC内で処理します。広告・自動更新・更新確認はありません。[保存データと通信](PRIVACY.md)をご確認ください。

この版は [GNU GPL v3 のみ](LICENSE) で利用・改変・再配布できます。旧版には各版の利用条件が適用されます。

[Code signing policy](SIGNING.md)

[セキュリティ](SECURITY.md) · [ソースからビルド](docs/guide.md#ビルド)

© 2026 Neo Axis Systems · [neoaxis.systems@gmail.com](mailto:neoaxis.systems@gmail.com)
