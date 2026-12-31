using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using ProtoBridge.WinForms;
using Sample.Contract;
using Sample.Impl;

namespace Sample.Host
{
    /// <summary>
    /// 窓。どの画面でも同じもので、中身は web/src/screens にある。画面を足してもここは変わらない。
    /// 新しい API を作ったときだけ、Register を 1 行足す。
    /// </summary>
    [System.ComponentModel.DesignerCategory("Code")]
    internal sealed class ScreenForm : Form
    {
#if DEBUG
        private const bool IsDebugBuild = true;
#else
        private const bool IsDebugBuild = false;
#endif

        private readonly WebView2 _webView = new WebView2 { Dock = DockStyle.Fill };
        private readonly WebViewBridge _bridge;

        public ScreenForm(string screen, LoginUser user, SampleDatabase db)
        {
            Screen = screen;
            User = user;
            Text = "開いています…";
            ClientSize = new Size(1100, 720);
            Controls.Add(_webView);

            _bridge = new WebViewBridge(_webView, new WebViewBridgeOptions("ProtoBridge.Sample")
            {
                Screen = screen,
                // 配布した exe を環境変数で別の URL に向けられないよう、開発サーバーへの接続は Debug だけ
                DevServerUrl = IsDebugBuild ? Environment.GetEnvironmentVariable("WEBVIEW2_BRIDGE_DEV_URL") : null,
                DevMode = IsDebugBuild || Environment.GetEnvironmentVariable("WEBVIEW2_BRIDGE_DEV") == "1",
            });
            var currentUser = new FixedUser(user);
            _bridge.Dispatcher.Register(new SessionApi(currentUser));
            _bridge.Dispatcher.Register(new PartsApi(db, currentUser));
            _bridge.Dispatcher.Register(new StocktakeApi(db, _bridge));
            _bridge.Dispatcher.UnhandledException += (method, ex) => System.Diagnostics.Trace.TraceError($"{method}: {ex}");

            Load += OnLoad;
            FormClosed += (_, _) => _bridge.Dispose();
        }

        public string Screen { get; }

        public LoginUser User { get; }

        private async void OnLoad(object? sender, EventArgs e)
        {
            try
            {
                var missing = _bridge.Dispatcher.FindMissingMethods(typeof(IPartsApi).Assembly);
                if (missing.Any()) throw new InvalidOperationException($"実装を登録していません: {string.Join(", ", missing)}");
                await _bridge.StartAsync();

                // 窓のタイトルは画面の <title> に合わせる。画面の名前の一覧を C# にも持たずに済む
                var core = _webView.CoreWebView2;
                core.DocumentTitleChanged += (_, _) => Text = core.DocumentTitle;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "画面を開けませんでした", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }
    }
}
