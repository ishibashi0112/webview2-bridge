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
    /// <summary>窓。画面の中身は web/ にあり、ここでは WebView2 を置いて実装を登録するだけ</summary>
    [System.ComponentModel.DesignerCategory("Code")]
    internal sealed class MainForm : Form
    {
#if DEBUG
        private const bool IsDebugBuild = true;
#else
        private const bool IsDebugBuild = false;
#endif

        private readonly WebViewBridge _bridge;

        public MainForm()
        {
            Text = "部品在庫";
            ClientSize = new Size(1100, 720);
            StartPosition = FormStartPosition.CenterScreen;

            var webView = new WebView2 { Dock = DockStyle.Fill };
            Controls.Add(webView);

            _bridge = new WebViewBridge(webView, new WebViewBridgeOptions("ProtoBridge.Sample")
            {
                // 配布した exe を環境変数で別の URL に向けられないよう、開発サーバーへの接続は Debug だけ
                DevServerUrl = IsDebugBuild ? Environment.GetEnvironmentVariable("WEBVIEW2_BRIDGE_DEV_URL") : null,
                DevMode = IsDebugBuild || Environment.GetEnvironmentVariable("WEBVIEW2_BRIDGE_DEV") == "1",
            });
            _bridge.Dispatcher.Register(new PartsApi(_bridge));
            _bridge.Dispatcher.UnhandledException += (method, ex) => System.Diagnostics.Trace.TraceError($"{method}: {ex}");

            Load += OnLoad;
            FormClosed += (_, _) => _bridge.Dispose();
        }

        private async void OnLoad(object? sender, EventArgs e)
        {
            try
            {
                var missing = _bridge.Dispatcher.FindMissingMethods(typeof(IPartsApi).Assembly);
                if (missing.Any()) throw new InvalidOperationException($"実装を登録していません: {string.Join(", ", missing)}");
                await _bridge.StartAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "画面を開けませんでした", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }
    }
}
