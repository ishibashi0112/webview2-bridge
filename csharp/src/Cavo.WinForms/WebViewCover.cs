using System;
using System.Drawing;
using System.Windows.Forms;

namespace Cavo.WinForms
{
    /// <summary>
    /// WebView2 の上に重ねる表示。画面ができるまでの「Loading…」と、画面が止まったときの［読み直す］に使う。
    /// WebView2 の子ではなく隣に置く。子にすると、後から WebView2 が作る窓の下に隠れる
    /// </summary>
    internal sealed class WebViewCover : IDisposable
    {
        private readonly Control _webView;
        private readonly Control _content;
        private readonly Font? _ownedFont;

        private WebViewCover(Control webView, Control parent, Control content, Font? ownedFont)
        {
            _webView = webView;
            _content = content;
            _ownedFont = ownedFont;
            _content.Bounds = webView.Bounds;
            parent.Controls.Add(_content);
            _content.BringToFront();
            _webView.LocationChanged += FollowWebView;
            _webView.SizeChanged += FollowWebView;
        }

        /// <summary>画面ができるまでの文字。WebView2 が窓に置かれていなければ何も出さない</summary>
        public static WebViewCover? Loading(Control webView, LoadingOptions options)
        {
            if (webView.Parent is not Control parent) return null;
            var ownedFont = options.Font == null ? new Font("Segoe UI Semibold", 15f) : null;
            var label = new Label
            {
                AutoSize = false,
                Text = options.Text ?? "",
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false, // & をそのまま出す
                BackColor = options.BackColor,
                ForeColor = options.ForeColor,
                Font = options.Font ?? ownedFont,
            };
            return new WebViewCover(webView, parent, label, ownedFont);
        }

        /// <summary>画面が止まったことと、［読み直す］。ダイアログにしないのは、続けて止まるときも窓を閉じられるようにするため</summary>
        public static WebViewCover? Stopped(Control webView, Color backColor, Action reload)
        {
            if (webView.Parent is not Control parent) return null;
            var font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f);
            var message = new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.None,
                Margin = new Padding(16),
                Text = "画面が止まったため、表示できなくなりました。\n保存していなかった入力は残っていません。",
                TextAlign = ContentAlignment.MiddleCenter,
            };
            var button = new Button
            {
                AutoSize = true,
                Anchor = AnchorStyles.None,
                Padding = new Padding(16, 4, 16, 4),
                Text = "読み直す",
                BackColor = SystemColors.Control,
                ForeColor = SystemColors.ControlText,
            };
            button.Click += (_, _) => reload();

            var panel = new TableLayoutPanel
            {
                BackColor = backColor,
                ForeColor = backColor.GetBrightness() < 0.5f ? Color.White : Color.Black,
                Font = font,
                ColumnCount = 1,
                RowCount = 4,
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50)); // 上下の余りを半分ずつにして、真ん中に置く
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
            panel.Controls.Add(message, 0, 1);
            panel.Controls.Add(button, 0, 2);

            var cover = new WebViewCover(webView, parent, panel, font);
            button.Select();
            return cover;
        }

        public void Dispose()
        {
            _webView.LocationChanged -= FollowWebView;
            _webView.SizeChanged -= FollowWebView;
            _content.Parent?.Controls.Remove(_content);
            _content.Dispose();
            _ownedFont?.Dispose();
        }

        // 窓の大きさを変えても WebView2 と同じ所を覆う。Dock を写すと、ほかの部品との並びで位置がずれることがある
        private void FollowWebView(object? sender, EventArgs e) => _content.Bounds = _webView.Bounds;
    }
}
