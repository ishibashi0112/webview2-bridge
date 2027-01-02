using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Cavo.WinForms
{
    /// <summary>
    /// WebView2 と Dispatcher をつなぎ、画面を開く。
    ///   画面 → C#: postMessage → Dispatcher（別スレッド）→ 応答を postMessage で返す
    ///   C# → 画面: Emit → postMessage（どのスレッドから呼んでもよい）
    /// 土台の機能（画面の saveFile など）も同じ Dispatcher で受ける。名前は "cavo." で始まる
    /// </summary>
    public sealed class WebViewBridge : IBridgeEmitter, IDisposable
    {
        /// <summary>
        /// exe の中だけで通じる架空のホスト名。外には通信しない。
        /// 末尾を .local にすると、画面を開くたびに待ちが入って遅い（WebView2 の説明書に避けるよう書かれている）。
        /// .example は実在しないと決められている名前（RFC 6761）
        /// </summary>
        private const string VirtualHost = "app.example";

        private readonly WebView2 _webView;
        private readonly WebViewBridgeOptions _options;
        private readonly Uri _startUrl;
        private CoreWebView2? _core;
        private WebViewCover? _loading;
        private WebViewCover? _stopped;
        private bool _unresponsive;

        public WebViewBridge(WebView2 webView, WebViewBridgeOptions options)
        {
            _webView = webView ?? throw new ArgumentNullException(nameof(webView));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _startUrl = StartUrl(options);
            ErrorLog = ErrorLog.ForApp(options.AppName);
            Dispatcher = new Dispatcher { IncludeExceptionDetails = options.DevMode };
            Dispatcher.UnhandledException += (method, ex) => ErrorLog.Write($"{options.Screen} {method}", ex);
            if (options.FileSave is FileSaveOptions fileSave)
            {
                Dispatcher.Register(new FileSaveApi(
                    (title, fileName) => RunOnUiThreadAsync(() => SaveFileDialogs.Choose(_webView.FindForm(), title, fileName, fileSave.InitialFolder)),
                    SaveFileDialogs.Open));
            }
        }

        /// <summary>API の実装を登録する。StartAsync の前に済ませる</summary>
        public Dispatcher Dispatcher { get; }

        /// <summary>想定外のエラーの記録（%LOCALAPPDATA%\アプリ名\logs）。画面から呼ばれた処理の例外と、画面の JavaScript の想定外のエラーは、自動でここに残る</summary>
        public ErrorLog ErrorLog { get; }

        /// <summary>画面に保存していない変更があるか（画面側の setUnsaved）。窓を閉じる前の確認に使う</summary>
        public bool HasUnsavedChanges { get; private set; }

        private string AppDataFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), _options.AppName);

        /// <summary>WebView2 を準備して画面を開く。Form の Load から 1 回だけ呼ぶ</summary>
        public async Task StartAsync()
        {
            var useLocalFiles = _startUrl.Host == VirtualHost;
            if (useLocalFiles && !File.Exists(Path.Combine(_options.WebRoot, "index.html")))
            {
                throw new FileNotFoundException($"画面のファイルがありません。画面をビルドしてから exe をビルドしてください: {_options.WebRoot}");
            }

            if (_options.RememberWindow && _webView.FindForm() is Form form)
            {
                WindowMemory.Attach(form, WindowPlacements.ForApp(_options.AppName), string.IsNullOrEmpty(_options.Screen) ? "main" : _options.Screen!);
            }

            // WebView2 の立ち上げには 1 秒ほどかかる。その間も白いままにせず、画面ができるまで文字を出しておく
            if (_options.Loading != null) _webView.DefaultBackgroundColor = _options.Loading.BackColor; // 画面を描く前の一瞬も同じ色にする
            ShowLoading();

            // 既定の作業フォルダは exe の隣で、共有フォルダや Program Files に置くと書き込めず起動できない
            await _webView.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, Path.Combine(AppDataFolder, "WebView2")));

            _core = _webView.CoreWebView2;
            _core.Settings.AreDevToolsEnabled = _options.DevMode;
            _core.Settings.AreBrowserAcceleratorKeysEnabled = _options.DevMode;
            _core.Settings.AreHostObjectsAllowed = false;
            _core.Settings.IsStatusBarEnabled = false;
            _core.WebMessageReceived += OnWebMessageReceived;
            _core.ContentLoading += OnContentLoading;
            _core.NavigationStarting += OnNavigationStarting;
            _core.NewWindowRequested += OnNewWindowRequested;
            _core.DOMContentLoaded += OnPageReady;
            _core.NavigationCompleted += OnPageReady; // 開けなかったときも、エラーの画面が見えるよう消す
            _core.ProcessFailed += OnProcessFailed;
            _core.PermissionRequested += OnPermissionRequested;
            _core.ContextMenuRequested += OnContextMenuRequested;

            if (useLocalFiles)
            {
                _core.SetVirtualHostNameToFolderMapping(VirtualHost, _options.WebRoot, CoreWebView2HostResourceAccessKind.Allow);
            }
            _core.Navigate(_startUrl.AbsoluteUri);
        }

        public void Emit<T>(T payload) where T : class => Post(Dispatcher.NotificationJson(payload));

        /// <summary>
        /// 画面のスレッドで実行する。API の実装は別スレッドで動くので、ファイル選択などのダイアログはこれを通す。
        /// </summary>
        public Task<T> RunOnUiThreadAsync<T>(Func<T> action)
        {
            var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _webView.BeginInvoke(new Action(() =>
            {
                try
                {
                    completion.SetResult(action());
                }
                catch (Exception ex)
                {
                    completion.SetException(ex);
                }
            }));
            return completion.Task;
        }

        public void Dispose()
        {
            HideLoading();
            HideStopped();
            if (_core == null) return;
            _core.WebMessageReceived -= OnWebMessageReceived;
            _core.ContentLoading -= OnContentLoading;
            _core.NavigationStarting -= OnNavigationStarting;
            _core.NewWindowRequested -= OnNewWindowRequested;
            _core.DOMContentLoaded -= OnPageReady;
            _core.NavigationCompleted -= OnPageReady;
            _core.ProcessFailed -= OnProcessFailed;
            _core.PermissionRequested -= OnPermissionRequested;
            _core.ContextMenuRequested -= OnContextMenuRequested;
            _core = null;
        }

        /// <summary>画面の HTML を読み終えた。ここからは画面（index.html）が読み込み中の表示を受け持つ</summary>
        private void OnPageReady(object? sender, EventArgs e) => HideLoading();

        private void ShowLoading()
        {
            HideLoading();
            if (_options.Loading is LoadingOptions loading) _loading = WebViewCover.Loading(_webView, loading);
        }

        private void HideLoading()
        {
            _loading?.Dispose();
            _loading = null;
        }

        private void HideStopped()
        {
            _stopped?.Dispose();
            _stopped = null;
        }

        /// <summary>WebView2 のプロセスが落ちた、または応答しない。記録に残し、自分では直らないものだけ利用者に知らせる</summary>
        private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
        {
            var unresponsive = e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive;
            if (unresponsive && _unresponsive) return; // 応答が戻るまで数秒ごとに届くので、記録は 1 回だけ
            _unresponsive = unresponsive;
            ErrorLog.Write($"{_options.Screen} 画面の停止", $"{e.ProcessFailedKind} {e.Reason} 終了コード {e.ExitCode} {e.ProcessDescription}".TrimEnd());

            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
            {
                HasUnsavedChanges = false; // 入力はもう無い。窓を閉じるときに確認を出さない
                HideLoading();
                HideStopped();
                _stopped = WebViewCover.Stopped(_webView, _options.Loading?.BackColor ?? Color.White, () =>
                {
                    HideStopped();
                    ShowLoading();
                    _core?.Reload();
                });
            }
            else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
            {
                CloseWindow();
            }
            // GPU などのほかのプロセスは、WebView2 が自分で作り直す
        }

        /// <summary>ブラウザの本体が落ちると、この WebView2 はもう使えない。同じ exe の窓は本体を共有していて全部に届くので、ダイアログは 1 回だけ出す</summary>
        private void CloseWindow()
        {
            HasUnsavedChanges = false;
            _core = null; // 落ちた後に触ると例外になる
            if (_webView.FindForm() is not Form form) return;
            form.BeginInvoke(new Action(() =>
            {
                if (!_tellingBrowserExit)
                {
                    _tellingBrowserExit = true;
                    try
                    {
                        CavoApplication.ShowError("画面を表示する部品（WebView2）が止まったため、窓を閉じます。もう一度開いてください。\n\n保存していなかった入力は残っていません。", "画面が止まりました");
                    }
                    finally
                    {
                        _tellingBrowserExit = false;
                    }
                }
                form.Close();
            }));
        }

        private static bool _tellingBrowserExit;

        /// <summary>許したもの以外は、利用者に聞かずに断る。聞くと、画面に紛れ込んだものの求めにも「許可」を押せてしまう</summary>
        private void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
        {
            if (e.PermissionKind == CoreWebView2PermissionKind.Autoplay) return; // 音や動画の自動再生は、ブラウザの決まりに任せる
            e.State = IsAppUrl(e.Uri) && _options.AllowedPermissions.Contains(e.PermissionKind) ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
            e.SavesInProfile = false; // 覚えさせると、後から AllowedPermissions を変えても効かない
        }

        /// <summary>右クリックのメニューに残すもの。名前は WebView2 の英語の項目名</summary>
        private static readonly HashSet<string> EditingMenuItems = new HashSet<string> { "undo", "redo", "cut", "copy", "paste", "pasteAndMatchStyle", "pasteAsPlainText", "selectAll" };

        /// <summary>再読み込みや「戻る」は、F5 を止めていても右クリックから押せて、入力が消える。編集の項目だけにする</summary>
        private void OnContextMenuRequested(object? sender, CoreWebView2ContextMenuRequestedEventArgs e)
        {
            if (_options.DevMode) return;
            for (var i = e.MenuItems.Count - 1; i >= 0; i--)
            {
                if (!EditingMenuItems.Contains(e.MenuItems[i].Name)) e.MenuItems.RemoveAt(i);
            }
            if (e.MenuItems.Count == 0) e.Handled = true; // 空のメニューを出さない
        }

        private async void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!IsAppUrl(e.Source)) return; // 自分の画面以外からは C# を呼ばせない
            var request = e.WebMessageAsJson;
            if (request == "\"cavo:unsaved\"" || request == "\"cavo:saved\"")
            {
                HasUnsavedChanges = request == "\"cavo:unsaved\""; // 続けて届いても順番が入れ替わらないよう、別スレッドに渡さない
                return;
            }
            if (request.StartsWith("{\"cavo\":", StringComparison.Ordinal))
            {
                WriteScreenError(request);
                return;
            }
            try
            {
                // DB の処理などで窓が固まらないよう、実装は別スレッドで動かす
                var response = await Task.Run(() => Dispatcher.HandleAsync(request));
                if (response != null) Post(response);
            }
            catch (Exception ex)
            {
                ErrorLog.Write($"{_options.Screen} 応答", ex);
            }
        }

        /// <summary>画面の JavaScript の想定外のエラー（client の webView2Transport が送る）を記録に残す</summary>
        private void WriteScreenError(string json)
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                if (Text(root, "cavo") != "error") return;
                var text = $"{Text(root, "message")}{Environment.NewLine}{Text(root, "stack")}{Environment.NewLine}{Text(root, "url")}".Trim();
                ErrorLog.Write($"{_options.Screen} 画面", text.Length <= MaxScreenErrorLength ? text : text.Substring(0, MaxScreenErrorLength) + "…");
            }
            catch (JsonException)
            {
                // 形が違うものは捨てる。記録のために画面を止めない
            }
        }

        private const int MaxScreenErrorLength = 10000;

        private static string Text(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

        /// <summary>別の画面に移った、または再読込した。前の画面の変更はもう無い</summary>
        private void OnContentLoading(object? sender, CoreWebView2ContentLoadingEventArgs e) => HasUnsavedChanges = false;

        private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
        {
            if (IsAppUrl(e.Uri)) return;
            e.Cancel = true;
            OpenInBrowser(e.Uri);
        }

        private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            e.Handled = true;
            if (!IsAppUrl(e.Uri)) OpenInBrowser(e.Uri);
        }

        private void Post(string json)
        {
            if (_webView.IsDisposed || !_webView.IsHandleCreated) return;
            _webView.BeginInvoke(new Action(() =>
            {
                try
                {
                    _core?.PostWebMessageAsJson(json);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[Cavo] {ex}"); // 窓を閉じている途中など
                }
            }));
        }

        private bool IsAppUrl(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            Uri.Compare(uri, _startUrl, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;

        /// <summary>外部のリンクは既定のブラウザで開く。http(s) 以外（file: など）は開かない</summary>
        private static void OpenInBrowser(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return;
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }

        private static Uri StartUrl(WebViewBridgeOptions options)
        {
            var screen = string.IsNullOrEmpty(options.Screen) ? "" : "screen=" + Uri.EscapeDataString(options.Screen);
            if (!string.IsNullOrWhiteSpace(options.DevServerUrl)) return new UriBuilder(options.DevServerUrl) { Query = screen }.Uri;

            // 入れ替えた後に WebView2 のキャッシュから古い画面が出ないよう、index.html の更新日時を付ける
            // （js / css は Vite がファイル名に内容のハッシュを付けるので、index.html さえ新しければよい）
            var stamp = File.GetLastWriteTimeUtc(Path.Combine(options.WebRoot, "index.html")).Ticks.ToString(CultureInfo.InvariantCulture);
            return new Uri($"https://{VirtualHost}/index.html?v={stamp}&{screen}");
        }
    }
}
