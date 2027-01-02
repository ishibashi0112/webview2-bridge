using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using Microsoft.Web.WebView2.Core;

namespace Cavo.WinForms
{
    public sealed class WebViewBridgeOptions
    {
        /// <param name="appName">アプリの名前。WebView2 の作業フォルダとエラーの記録の場所（%LOCALAPPDATA%\appName）に使う。同じ名前の窓は、WebView2 のプロセスを共有する</param>
        public WebViewBridgeOptions(string appName) => AppName = appName;

        public string AppName { get; }

        /// <summary>開く画面の名前。URL の ?screen= で画面側に渡る。1 つの exe に複数の画面を入れるときに使う</summary>
        public string? Screen { get; set; }

        /// <summary>画面のファイル（vite build の dist）を置いたフォルダ。既定は exe の隣の wwwroot</summary>
        public string WebRoot { get; set; } = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot");

        /// <summary>Vite の開発サーバーの URL（http://localhost:5173）。指定すると WebRoot の代わりにこちらを開く</summary>
        public string? DevServerUrl { get; set; }

        /// <summary>
        /// 開発モード。true のときだけ F12（開発者ツール）と F5（再読込）などが効き、想定外の例外の内容も画面へ返る。
        /// 本番で false にするのは、F5 で入力中の内容が確認なしに消えるのを防ぐため
        /// </summary>
        public bool DevMode { get; set; }

        /// <summary>
        /// 画面の saveFile（ファイルの保存）を受ける。null（既定）なら受けない。
        /// 受けると、画面が作ったファイルを「名前を付けて保存」で選ばせて書き、頼まれれば既定のアプリで開く
        /// </summary>
        public FileSaveOptions? FileSave { get; set; }

        /// <summary>
        /// 画面ができるまで窓に出す表示（WebView2 の立ち上げ中）。既定は白地に灰色の「Loading…」。null にすると出さない。
        /// 画面の index.html にも同じ色・大きさの表示を置くと、切り替わりが見えない
        /// </summary>
        public LoadingOptions? Loading { get; set; } = new LoadingOptions();

        /// <summary>
        /// 窓の位置・大きさ・最大化を画面（Screen）ごとに覚え、次はそこに開く。既定は true。
        /// 覚える場所は %LOCALAPPDATA%\appName\windows.json
        /// </summary>
        public bool RememberWindow { get; set; } = true;

        /// <summary>
        /// 画面に使わせるブラウザの機能。ここに無いもの（カメラ、マイク、位置情報、通知など）は、利用者に聞かずに断る。
        /// 既定はクリップボードの読み取り（表への貼り付けに要る）だけ。足すときは AllowedPermissions = { CoreWebView2PermissionKind.Camera }
        /// </summary>
        public ISet<CoreWebView2PermissionKind> AllowedPermissions { get; } = new HashSet<CoreWebView2PermissionKind> { CoreWebView2PermissionKind.ClipboardRead };
    }

    public sealed class FileSaveOptions
    {
        /// <summary>「名前を付けて保存」で最初に開くフォルダ。指定しない・無いときは Windows が決める（前に保存したフォルダなど）</summary>
        public string? InitialFolder { get; set; }
    }

    public sealed class LoadingOptions
    {
        /// <summary>出す文字。"" にすると背景の色だけになる</summary>
        public string Text { get; set; } = "Loading…";

        /// <summary>背景の色。画面の背景（index.html の html の background）と同じにする。WebView2 が画面を描く前の色にもなる</summary>
        public Color BackColor { get; set; } = Color.White;

        /// <summary>文字の色</summary>
        public Color ForeColor { get; set; } = Color.FromArgb(0x86, 0x8E, 0x96);

        /// <summary>文字の書体。null（既定）なら Segoe UI Semibold 15pt。画面の CSS の font: 600 20px "Segoe UI" と同じ大きさ</summary>
        public Font? Font { get; set; }
    }
}
