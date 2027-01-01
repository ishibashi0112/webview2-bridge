using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Cavo;
using Cavo.WinForms;
using Sample.Impl;

namespace Sample.Host
{
    internal static class Program
    {
        /// <summary>アプリの名前。利用者の PC の %LOCALAPPDATA%\Cavo.Sample に、WebView2 の作業フォルダとエラーの記録ができる</summary>
        public const string AppName = "Cavo.Sample";

        [STAThread]
        private static void Main(string[] args) => CavoApplication.Run(() => new SampleApplication(), args);
    }

    /// <summary>
    /// 1 つの exe で複数の画面を開く。もう一度起動されたら、動いている exe の中に窓を足す（CavoApplication）。
    /// exe をいくつも動かすより、WebView2 のメモリが少なくて済む。
    /// ここに書くのは「起動の引数から窓を作る」ことだけ。落ちたときの表示と記録は CavoApplication がする。
    /// </summary>
    internal sealed class SampleApplication : CavoApplication
    {
        private readonly SampleDatabase _db = new SampleDatabase();

        public SampleApplication() : base(Program.AppName)
        {
        }

        /// <summary>同じ人が同じ画面を開いていれば、その窓を返す。開けなければ StartupException（文がそのまま利用者に見える）</summary>
        protected override Form CreateWindow(IReadOnlyList<string> args)
        {
            // 窓を開くたびに読む。2 回目からの起動は動いている exe に届くので、設定を直せば exe を閉じなくても効く
            var settings = JsonSettings.Load<HostSettings>(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, HostSettings.FileName));
            var launch = LaunchArguments.Parse(args);
            var userId = launch.UserId ?? settings.DefaultUser;
            var user = _db.FindUser(userId) ?? throw new StartupException($"利用者 {userId} は登録されていません。");

            return OpenWindows<ScreenForm>().FirstOrDefault(w => w.Screen == launch.Screen && w.User.Id == user.Id)
                ?? new ScreenForm(launch.Screen, user, _db);
        }
    }
}
