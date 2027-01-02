using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Cavo.WinForms;
using Sample.Impl;

namespace Sample.Host
{
    /// <summary>
    /// 窓。どの画面でも同じもので、中身は web/src/screens にある。画面や API を足してもここは変わらない。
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
            Text = "在庫管理"; // 画面を開くと、画面の <title> に変わる
            ClientSize = new Size(1100, 720);
            Controls.Add(_webView);

            _bridge = new WebViewBridge(_webView, new WebViewBridgeOptions(Program.AppName)
            {
                Screen = screen,
                // 配布した exe を環境変数で別の URL に向けられないよう、開発サーバーへの接続は Debug だけ
                DevServerUrl = IsDebugBuild ? Environment.GetEnvironmentVariable("CAVO_DEV_URL") : null,
                DevMode = IsDebugBuild || Environment.GetEnvironmentVariable("CAVO_DEV") == "1",
                FileSave = new FileSaveOptions(), // 画面の saveFile（CSV で保存）を受ける
                // 画面ができるまでの「Loading…」。色は web/index.html の .cavo-loading とそろえる
                Loading = new LoadingOptions { BackColor = ColorTranslator.FromHtml("#f3f6f5"), ForeColor = ColorTranslator.FromHtml("#98a6a7") },
            });
            Apis.Register(_bridge.Dispatcher, db, new FixedUser(user), _bridge);

            Load += OnLoad;
            FormClosing += OnFormClosing;
            FormClosed += (_, _) => _bridge.Dispose();
        }

        public string Screen { get; }

        public LoginUser User { get; }

        private async void OnLoad(object? sender, EventArgs e)
        {
            try
            {
                await _bridge.StartAsync();

                // 窓のタイトルは画面の <title> に合わせる。画面の名前の一覧を C# にも持たずに済む
                var core = _webView.CoreWebView2;
                core.DocumentTitleChanged += (_, _) => Text = core.DocumentTitle;
            }
            catch (Exception ex)
            {
                _bridge.ErrorLog.Write($"{Screen} 起動", ex);
                MessageBox.Show(this, ex.Message, "画面を開けませんでした", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        private void OnFormClosing(object? sender, FormClosingEventArgs e)
        {
            if (!_bridge.HasUnsavedChanges) return;
            var answer = MessageBox.Show(this, "保存していない変更があります。閉じてもよいですか？", Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.OK) e.Cancel = true;
        }
    }
}
