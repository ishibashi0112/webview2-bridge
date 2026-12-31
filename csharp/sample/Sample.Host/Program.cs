using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualBasic.ApplicationServices;
using Sample.Impl;

namespace Sample.Host
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                new SampleApplication().Run(args);
            }
            catch (CantStartSingleInstanceException)
            {
                SampleApplication.ShowError("先に開いている画面が応答しません。少し待ってから、もう一度開いてください。");
            }
        }
    }

    /// <summary>
    /// 1 つの exe で複数の画面を開く。メニューから画面ごとに起動されても、動いている exe があればその中に窓を足す。
    /// 画面ごとに exe を動かすより、WebView2 のメモリが少なくて済む。
    /// 二重起動の検出と引数の受け渡しは、.NET Framework に入っている部品（VB の「単一インスタンス」と同じもの）に任せる。
    /// </summary>
    internal sealed class SampleApplication : WindowsFormsApplicationBase
    {
        private readonly SampleDatabase _db = new SampleDatabase();
        private readonly List<ScreenForm> _windows = new List<ScreenForm>();

        public SampleApplication()
        {
            IsSingleInstance = true;
            ShutdownStyle = ShutdownMode.AfterAllFormsClose;
        }

        /// <summary>最初の起動</summary>
        protected override bool OnStartup(StartupEventArgs e) => CreateWindow(e.CommandLine) != null;

        protected override void OnCreateMainForm() => MainForm = _windows[0];

        /// <summary>2 回目からの起動。引数だけがここに届き、起動された側の exe はすぐ終わる</summary>
        protected override void OnStartupNextInstance(StartupNextInstanceEventArgs e)
        {
            e.BringToForeground = false; // 最初の窓ではなく、頼まれた窓を前に出す
            var window = CreateWindow(e.CommandLine);
            if (window == null) return;
            window.Show();
            if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
            window.Activate();
        }

        /// <summary>同じ人が同じ画面を開いていれば、その窓を返す。引数が正しくなければ、知らせて null を返す</summary>
        private ScreenForm? CreateWindow(IReadOnlyList<string> args)
        {
            var launch = LaunchArguments.Parse(args);
            var user = launch == null ? null : _db.FindUser(launch.UserId);
            if (launch == null || user == null)
            {
                ShowError("メニューから開いてください。\n\n起動の例: Sample.Host.exe stock --user 1001");
                return null;
            }

            var window = _windows.FirstOrDefault(w => w.Screen == launch.Screen && w.User.Id == user.Id);
            if (window != null) return window;
            window = new ScreenForm(launch.Screen, user, _db);
            window.FormClosed += (_, _) => _windows.Remove(window);
            _windows.Add(window);
            return window;
        }

        public static void ShowError(string message) => MessageBox.Show(message, "開けませんでした", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
