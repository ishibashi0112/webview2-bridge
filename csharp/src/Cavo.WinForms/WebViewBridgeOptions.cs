using System;
using System.IO;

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
    }

    public sealed class FileSaveOptions
    {
        /// <summary>「名前を付けて保存」で最初に開くフォルダ。指定しない・無いときは Windows が決める（前に保存したフォルダなど）</summary>
        public string? InitialFolder { get; set; }
    }
}
