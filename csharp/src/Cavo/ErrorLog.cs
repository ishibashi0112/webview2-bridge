using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Cavo
{
    /// <summary>
    /// 想定外のエラーの記録。1 日 1 ファイル（error-yyyyMMdd.log）に足していく。
    /// 画面には決まった文面しか出さないので、原因はここを見て調べる。
    /// </summary>
    public sealed class ErrorLog
    {
        private static readonly object FileLock = new object(); // 窓ごとに作っても、書く先は同じファイル

        public ErrorLog(string folder) => Folder = folder;

        public string Folder { get; }

        /// <summary>アプリの記録の場所 %LOCALAPPDATA%\アプリ名\logs。exe の起動と窓が同じ場所に書く</summary>
        public static ErrorLog ForApp(string appName) =>
            new ErrorLog(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), appName, "logs"));

        /// <summary>1 件書く。書けなくても例外は投げない（記録の失敗で、元のエラーの扱いを変えないため）</summary>
        /// <param name="where">どこで起きたか。例: "stock parts.search"</param>
        public void Write(string where, Exception exception) => Write(where, exception.ToString());

        /// <summary>1 件書く。画面側のエラーなど、例外の形で無いもの</summary>
        public void Write(string where, string text)
        {
            try
            {
                var now = DateTime.Now;
                var file = Path.Combine(Folder, "error-" + now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".log");
                var time = now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
                lock (FileLock)
                {
                    Directory.CreateDirectory(Folder);
                    File.AppendAllText(file, $"{time} {where}{Environment.NewLine}{text}{Environment.NewLine}{Environment.NewLine}");
                }
            }
            catch (Exception ex)
            {
                Trace.TraceWarning($"[Cavo] エラーを記録できませんでした: {ex.Message}");
            }
        }
    }
}
