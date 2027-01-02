using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Cavo.WinForms
{
    /// <summary>窓を前に閉じたときの位置と大きさで開き、閉じるときに覚える（WebViewBridgeOptions.RememberWindow）</summary>
    internal static class WindowMemory
    {
        /// <summary>同じ画面の窓をもう 1 つ開いたとき、ぴったり重ならないようにずらす幅</summary>
        private const int Cascade = 30;

        /// <summary>窓が見える前（Form の Load）に呼ぶ</summary>
        public static void Attach(Form form, WindowPlacements placements, string name)
        {
            if (placements.Find(name) is WindowPlacement saved) Restore(form, saved);
            form.FormClosed += (_, _) => placements.Save(name, Current(form));
        }

        private static void Restore(Form form, WindowPlacement saved)
        {
            var sizable = form.FormBorderStyle == FormBorderStyle.Sizable || form.FormBorderStyle == FormBorderStyle.SizableToolWindow;
            var size = sizable ? new Size(saved.Width, saved.Height) : form.Size;
            var location = new Point(saved.Left, saved.Top);
            while (Application.OpenForms.OfType<Form>().Any(other => other != form && other.Visible && other.WindowState == FormWindowState.Normal && other.Location == location))
            {
                location.Offset(Cascade, Cascade);
            }

            var workAreas = Screen.AllScreens.OrderByDescending(screen => screen.Primary).Select(screen => screen.WorkingArea).ToList();
            var bounds = WindowPlacements.Fit(new Rectangle(location, size), workAreas);
            form.StartPosition = FormStartPosition.Manual;
            form.Bounds = bounds;
            form.Bounds = bounds; // 拡大率の違うモニターへ移ると Windows が大きさを変えるので、移った後にもう一度決める
            if (saved.Maximized && form.MaximizeBox) form.WindowState = FormWindowState.Maximized;
        }

        private static WindowPlacement Current(Form form)
        {
            var bounds = form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds;
            return new WindowPlacement
            {
                Left = bounds.Left,
                Top = bounds.Top,
                Width = bounds.Width,
                Height = bounds.Height,
                Maximized = form.WindowState == FormWindowState.Maximized,
            };
        }
    }
}
