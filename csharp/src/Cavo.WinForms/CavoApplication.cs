using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.VisualBasic.ApplicationServices;

namespace Cavo.WinForms
{
    /// <summary>
    /// exe の起動。1 つの exe で複数の窓を開き、もう一度起動されたら、動いている exe の中に窓を足す。
    /// アプリは CreateWindow（起動の引数から窓を作る）だけを書く。
    ///
    /// 起動で失敗しても黙って終わらないよう、次のことを引き受ける。
    /// - 窓を作る途中の例外は、文をいちばん手前のダイアログに出し、エラーの記録（%LOCALAPPDATA%\アプリ名\logs）に残す
    /// - 2 回目からの起動は、動いている exe に引数を渡してすぐ終わる。その exe が開く窓やダイアログが前に出られるよう、前に出す権利を譲る
    /// - 窓のスレッドで起きた想定外の例外も、知らせて記録に残す（exe は終わらない）
    ///
    /// 二重起動の検出と引数の受け渡しは、.NET Framework に入っている WindowsFormsApplicationBase に任せる。
    /// </summary>
    public abstract class CavoApplication
    {
        private const int AnyProcess = -1;

        /// <param name="appName">アプリの名前。エラーの記録の場所（%LOCALAPPDATA%\appName\logs）になる。WebViewBridgeOptions と同じ名前にする</param>
        protected CavoApplication(string appName)
        {
            AppName = appName;
            ErrorLog = ErrorLog.ForApp(appName);
        }

        public string AppName { get; }

        /// <summary>エラーの記録。WebViewBridge と同じファイルに書く</summary>
        public ErrorLog ErrorLog { get; }

        /// <summary>
        /// 起動の引数から窓を作って返す。最初の起動と、2 回目からの起動のたびに呼ばれる。
        /// 同じ窓がもう開いていれば、新しく作らずにそれを返してよい（OpenWindows で探す）。返した窓は前に出る。
        /// 開けないときは StartupException を投げる。文がそのまま利用者に見える。
        /// </summary>
        protected abstract Form CreateWindow(IReadOnlyList<string> args);

        /// <summary>この exe で開いている窓のうち、型が T のもの</summary>
        protected static IEnumerable<T> OpenWindows<T>() where T : Form => Application.OpenForms.OfType<T>().ToList();

        /// <summary>
        /// exe を動かす。Main から呼ぶ。
        /// <code>[STAThread] static void Main(string[] args) => CavoApplication.Run(() => new MyApplication(), args);</code>
        /// </summary>
        public static void Run(Func<CavoApplication> create, string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            AllowSetForegroundWindow(AnyProcess);

            CavoApplication? app = null;
            try
            {
                app = create();
                var log = app.ErrorLog;
                // 窓以外のスレッドの例外は exe が終わる。せめて記録に残す
                AppDomain.CurrentDomain.UnhandledException += (_, e) => log.Write("想定外のエラー（窓以外のスレッド）", e.ExceptionObject?.ToString() ?? "");
                new Host(app).Run(args);
            }
            catch (CantStartSingleInstanceException)
            {
                ShowError("先に開いている画面が応答しません。少し待ってから、もう一度開いてください。");
            }
            catch (Exception ex)
            {
                if (app != null) app.ShowUnexpected("起動するときに", ex);
                else ShowError($"起動するときに想定外のエラーが起きました。\n\n{ex.Message}");
            }
        }

        /// <summary>
        /// 開けなかったことなどを知らせる。窓がまだ無いときも、ほかの窓（コマンドプロンプトなど）の後ろに隠れないよう、いちばん手前に出す
        /// </summary>
        public static void ShowError(string message, string title = "開けませんでした")
        {
            using var owner = new Form
            {
                TopMost = true,
                ShowInTaskbar = false,
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.CenterScreen,
                Size = new Size(1, 1),
                Opacity = 0,
            };
            owner.Show();
            owner.Activate();
            MessageBox.Show(owner, message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        /// <summary>想定外のエラー。中身は記録に残し、ダイアログには要点と記録の場所を出す</summary>
        /// <param name="action">何をしていたか。「起動するときに」「窓を開くときに」など</param>
        public void ShowUnexpected(string action, Exception exception, string title = "開けませんでした")
        {
            ErrorLog.Write($"{action}想定外のエラー", exception);
            ShowError($"{action}想定外のエラーが起きました。\n\n{exception.Message}\n\n詳しくは {ErrorLog.Folder} の error-日付.log にあります。", title);
        }

        /// <summary>CreateWindow を呼ぶ。開けなければ、知らせて記録に残し、null を返す</summary>
        private Form? OpenWindow(IReadOnlyList<string> args)
        {
            try
            {
                return CreateWindow(args);
            }
            catch (StartupException ex)
            {
                ErrorLog.Write("開けませんでした", ex);
                ShowError(ex.Message);
                return null;
            }
            catch (Exception ex)
            {
                // ここで黙ると、2 回目からの起動では何も出ずに終わってしまう
                ShowUnexpected("窓を開くときに", ex);
                return null;
            }
        }

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int processId);

        /// <summary>WindowsFormsApplicationBase の決まりごとを、アプリから隠す</summary>
        private sealed class Host : WindowsFormsApplicationBase
        {
            private readonly CavoApplication _app;
            private Form? _first;

            public Host(CavoApplication app)
            {
                _app = app;
                IsSingleInstance = true;
                ShutdownStyle = ShutdownMode.AfterAllFormsClose;
                UnhandledException += OnUnhandledException;
            }

            /// <summary>最初の起動。窓を開けなければ exe を終える</summary>
            protected override bool OnStartup(StartupEventArgs e)
            {
                _first = _app.OpenWindow(e.CommandLine);
                return _first != null;
            }

            protected override void OnCreateMainForm() => MainForm = _first;

            /// <summary>2 回目からの起動。引数だけがここに届き、起動された側の exe はすぐ終わる</summary>
            protected override void OnStartupNextInstance(StartupNextInstanceEventArgs e)
            {
                e.BringToForeground = false; // 最初の窓ではなく、頼まれた窓を前に出す
                var window = _app.OpenWindow(e.CommandLine);
                if (window == null) return;
                window.Show();
                if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
                window.Activate();
            }

            /// <summary>窓のスレッドの想定外の例外。知らせて記録に残し、exe は続ける（ほかの窓の入力を失わないため）</summary>
            private void OnUnhandledException(object sender, Microsoft.VisualBasic.ApplicationServices.UnhandledExceptionEventArgs e)
            {
                e.ExitApplication = false;
                _app.ShowUnexpected("", e.Exception, "エラー");
            }
        }
    }
}
