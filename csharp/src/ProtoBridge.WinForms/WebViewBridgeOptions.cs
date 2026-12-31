using System;
using System.IO;

namespace ProtoBridge.WinForms
{
    public sealed class WebViewBridgeOptions
    {
        /// <param name="appName">アプリの名前。WebView2 の作業フォルダ（%LOCALAPPDATA%\appName）に使うので、アプリごとに変える</param>
        public WebViewBridgeOptions(string appName) => AppName = appName;

        public string AppName { get; }

        /// <summary>画面のファイル（vite build の dist）を置いたフォルダ。既定は exe の隣の wwwroot</summary>
        public string WebRoot { get; set; } = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot");

        /// <summary>Vite の開発サーバーの URL（http://localhost:5173）。指定すると WebRoot の代わりにこちらを開く</summary>
        public string? DevServerUrl { get; set; }

        /// <summary>
        /// 開発モード。true のときだけ F12（開発者ツール）と F5（再読込）などが効き、想定外の例外の内容も画面へ返る。
        /// 本番で false にするのは、F5 で入力中の内容が確認なしに消えるのを防ぐため
        /// </summary>
        public bool DevMode { get; set; }
    }
}
