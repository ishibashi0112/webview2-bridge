using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace Cavo.WinForms
{
    /// <summary>画面の saveFile の、窓の側の半分（WebViewBridgeOptions.FileSave）。「名前を付けて保存」を出し、書いたファイルを開く</summary>
    internal static class SaveFileDialogs
    {
        /// <summary>選んだ場所。［キャンセル］なら null。窓のスレッドで呼ぶ</summary>
        public static string? Choose(IWin32Window? owner, string title, string fileName, string? initialFolder)
        {
            var ext = Path.GetExtension(fileName);
            using var dialog = new SaveFileDialog
            {
                Title = title,
                Filter = FilterOf(ext),
                DefaultExt = ext.TrimStart('.'),
                AddExtension = ext != "",
                OverwritePrompt = true,
                FileName = fileName,
            };
            if (initialFolder != null && Directory.Exists(initialFolder)) dialog.InitialDirectory = initialFolder;
            var result = owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
            return result == DialogResult.OK ? dialog.FileName : null;
        }

        /// <summary>既定のアプリで開く。開くアプリが無ければ Win32Exception（FileSaveApi が OS の文の業務エラーにする）</summary>
        public static void Open(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();

        /// <summary>拡張子から種類の絞り込みを作る。最後に「すべてのファイル」を付ける</summary>
        internal static string FilterOf(string ext)
        {
            const string all = "すべてのファイル (*.*)|*.*";
            if (ext == "") return all;
            var name = ext.ToLowerInvariant() switch
            {
                ".xlsx" => "Excel ブック",
                ".xls" => "Excel 97-2003 ブック",
                ".csv" => "CSV (コンマ区切り)",
                ".tsv" => "TSV (タブ区切り)",
                ".txt" => "テキスト",
                ".pdf" => "PDF",
                ".json" => "JSON",
                ".zip" => "ZIP",
                ".docx" => "Word 文書",
                _ => ext.TrimStart('.').ToUpperInvariant() + " ファイル",
            };
            return $"{name} (*{ext})|*{ext}|{all}";
        }
    }
}
