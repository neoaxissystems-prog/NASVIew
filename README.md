<h1 align="center"><img src="docs/icon.png" width="48" height="48" alt=""> NASVIew</h1>

<p align="center">写真も、漫画も、PDFも。フォルダーや書庫からすぐに閲覧。</p>

[**0.37.0 Open Beta 1 · 新アイコン版**](https://github.com/neoaxissystems-prog/NASVIew/releases/tag/v0.37.0-beta.1.icon.1) ![Windows x64](https://img.shields.io/badge/Windows-x64-2368af) [![Downloads](https://img.shields.io/github/downloads/neoaxissystems-prog/NASVIew/total)](https://github.com/neoaxissystems-prog/NASVIew/releases) [![GPL v3](https://img.shields.io/badge/license-GPL--3.0--only-6741a5)](LICENSE)

**[English](README.en.md)**

[使い方](docs/guide.md) · [ショートカット](docs/shortcuts.md) · [FAQ](docs/faq.md) · [更新履歴](CHANGELOG.md)

## ダウンロード

Windows x64 · .NET Framework 4.8 · 日本語・英語

> **このバージョンは未署名です。** Windows が警告を表示したり起動を止めたりする場合があります。実行・展開前に[公開ページ](https://github.com/neoaxissystems-prog/NASVIew/releases/tag/v0.37.0-beta.1.icon.1)の SHA-256 と照合してください。保護機能は無効にしないでください。

| 種類 | 使い方 |
| --- | --- |
| [通常版](https://github.com/neoaxissystems-prog/NASVIew/releases/download/v0.37.0-beta.1.icon.1/NASVIew-0370-beta1-icon1-Setup-x64.exe) | NASVIew-0370-beta1-icon1-Setup-x64.exe を実行。更新時は先に本体を終了します。 |
| [ポータブル版](https://github.com/neoaxissystems-prog/NASVIew/releases/download/v0.37.0-beta.1.icon.1/NASVIew-0370-beta1-icon1-Portable-x64.zip) | 書き込み可能な場所に展開し、 NASVIew.portable を残し、NASVIew.exe を実行。 |

<p align="center"><a href="docs/browse-ja.gif"><img src="docs/browse-ja.gif" width="640" alt="下部のサムネイルで先頭を選び、6枚の写真を順番に表示"></a></p>

_写真はAI生成です。 [静止画で見る](viewer-ja.png)_

## 最初の1分

1. 画像・書庫・PDFをウィンドウにドロップします。フォルダーを選ぶときは **Ctrl+F**。
2. **← / →** で画像を送ります。画面の下端にポインターを移すと、上の写真のようにサムネイルが並びます。**Tab** で一覧を開けます。
3. **0** は画面にフィット、**1** は等倍です。縮小中は見たい場所を左長押しすると、離すまで等倍になります。

### 長押しで細部を確認

紫の丸は左ボタンを押している位置です。等倍で確認して、離すと元の倍率に戻ります。

<p align="center"><a href="docs/zoom-ja.gif"><img src="docs/zoom-ja.gif" width="640" alt="紫の丸は左ボタンを押している位置です。等倍で確認して、離すと元の倍率に戻ります。"></a></p>

## 閲覧と整理

- **写真を選ぶ**　一覧で複数選択し、星評価や一括変換ができます。重複画像と似た写真も探せます。
- **漫画を読む**　見開き、右開き、縦に続けて読む表示に対応。フォルダーの検索階層や書庫を含めるかも選べます。
- **あとで見る**　F でお気に入りに登録。グループで整理し、F5 でスライドショーを始められます。

### 見開きと右開き

**D** で見開きにし、**→** で2枚ずつ進みます。**Ctrl+D** で右開きにすると左右の画像が入れ替わります。戻るキーは **←** のままです。もう一度 **D** を押すと1枚表示に戻ります。

<p align="center"><a href="docs/spread-ja.gif"><img src="docs/spread-ja.gif" width="640" alt="見開きと右開き"></a></p>

### 縦スクロールで連続表示

**「開く ▾」→「縦スクロールで読む…」** を選び、ホイールで下にスクロールします。**「この位置で戻る」** を押すと、読んでいたページを通常表示で開けます。

<p align="center"><a href="docs/scroll-ja.gif"><img src="docs/scroll-ja.gif" width="312" alt="縦スクロールで連続表示"></a></p>

## 対応形式

| 種類 | 対応内容 |
|---|---|
| 画像 | JPEG、PNG、BMP、GIF、TIFF、ICO、一部のPSD |
| Windowsのコーデックに依存 | WebP、HEIC、AVIF、JXL、カメラRAWなど。アニメーションAVIFは一部対応 |
| 書庫 | 通常のZIP・CBZは内蔵対応。RAR・CBR・7Z・暗号化ZIPには別途 [7-Zip x64](https://www.7-zip.org/) が必要 |
| PDF | ページ送り、一覧、拡大。本文検索・編集・パスワード入力には非対応 |

## 動作確認とフィードバック

[確認手順と既知の制限](docs/beta.md)をまとめています。[不具合の報告・改善の提案](https://github.com/neoaxissystems-prog/NASVIew/issues/new/choose)をお寄せください。脆弱性は[非公開の窓口](SECURITY.md)へお願いします。

## NASVIewを応援する

NASVIewを気に入っていただけたら、[GitHub Sponsorsで開発を応援](https://github.com/sponsors/neoaxissystems-prog)していただけるとうれしいです。単発でも月額でもご支援いただけます。

ご支援は任意です。スポンサー限定の機能や特典はなく、どなたでもすべての機能を無料で使えます。

## プライバシーと利用条件

画像の検索と閲覧はPC内で処理します。広告・自動更新・更新確認はありません。[保存データと通信](PRIVACY.md)をご確認ください。

この版は [GNU GPL v3 のみ](LICENSE) で利用・改変・再配布できます。旧版には各版の利用条件が適用されます。

[Code signing policy](SIGNING.md)

[セキュリティ](SECURITY.md) · [ソースからビルド](docs/guide.md#ビルド)

© 2026 Neo Axis Systems · [neoaxis.systems@gmail.com](mailto:neoaxis.systems@gmail.com)
