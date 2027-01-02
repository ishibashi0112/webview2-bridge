using System;
using System.Drawing;
using System.Windows.Forms;

namespace Cavo.WinForms
{
    /// <summary>
    /// WebView2 が画面を描くまで、その上に重ねる表示（WebViewBridgeOptions.Loading）。
    /// WebView2 の子ではなく隣に置く。子にすると、後から WebView2 が作る窓の下に隠れる
    /// </summary>
    internal sealed class LoadingCover : IDisposable
    {
        private readonly Control _target;
        private readonly Label _label;
        private readonly Font? _ownedFont;

        private LoadingCover(Control target, Control parent, LoadingOptions options)
        {
            _target = target;
            _ownedFont = options.Font == null ? new Font("Segoe UI Semibold", 15f) : null;
            _label = new Label
            {
                AutoSize = false,
                Text = options.Text ?? "",
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false, // & をそのまま出す
                BackColor = options.BackColor,
                ForeColor = options.ForeColor,
                Font = options.Font ?? _ownedFont,
                Bounds = target.Bounds,
            };
            parent.Controls.Add(_label);
            _label.BringToFront();
            _target.LocationChanged += FollowTarget;
            _target.SizeChanged += FollowTarget;
        }

        /// <summary>WebView2 が窓に置かれていなければ何も出さない</summary>
        public static LoadingCover? Show(Control target, LoadingOptions options) =>
            target.Parent is Control parent ? new LoadingCover(target, parent, options) : null;

        public void Dispose()
        {
            _target.LocationChanged -= FollowTarget;
            _target.SizeChanged -= FollowTarget;
            _label.Parent?.Controls.Remove(_label);
            _label.Dispose();
            _ownedFont?.Dispose();
        }

        // 窓の大きさを変えても WebView2 と同じ所を覆う。Dock を写すと、ほかの部品との並びで位置がずれることがある
        private void FollowTarget(object? sender, EventArgs e) => _label.Bounds = _target.Bounds;
    }
}
