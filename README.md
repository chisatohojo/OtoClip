# OtoClip

OtoClip は、PC 上で再生されているシステム音声を WAV ファイルとして録音する Windows 向けの小型アプリです。画面録画は行わず、音声だけを保存します。

## 機能

- システム音声の録音開始 / 停止
- 録音中の経過時間表示
- 録音中インジケータ表示
- 保存先フォルダの選択
- `otoclip_YYYYMMDD_HHMMSS.wav` 形式の自動ファイル名
- 録音履歴の表示
- 録音ファイルを開く
- 保存フォルダを開く

## 必要環境

- Windows 10 / 11
- .NET 8 SDK

## 開発ビルド

```powershell
dotnet restore
dotnet build
dotnet run
```

## 配布用ビルド

```powershell
dotnet publish -c Release -r win-x64 --self-contained false
```

生成物は `bin/Release/net8.0-windows/win-x64/publish/` に出力されます。

## プライバシーと注意事項

- 録音はユーザーが録音開始ボタンを押した時のみ行われます。
- 録音ファイルは選択したローカルフォルダに保存されます。
- 外部送信機能やクラウド連携機能はありません。
- Web 会議、通話、配信、音楽、動画などを録音する場合は、利用者自身が著作権、利用規約、相手方の同意に注意してください。

## 今後の予定

- マイク音声録音
- システム音声とマイク音声のミックス
- MP3 / FLAC 保存
- ショートカットキー
- 音量メーター
- 入力 / 出力デバイス選択
