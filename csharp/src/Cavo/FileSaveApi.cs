using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cavo.BuiltIn;

namespace Cavo
{
    /// <summary>
    /// 画面の saveFile（@ishibashi0112/cavo）を受ける。通信の名前は "cavo.saveFile"。
    /// 保存先を選ぶ部分（「名前を付けて保存」）と開く部分は exe が渡す（Cavo.WinForms の WebViewBridgeOptions.FileSave）。
    /// ここは WinForms を知らないので、選ぶ部分を差し替えて確かめられる
    /// </summary>
    public sealed class FileSaveApi : IFileSaveApi
    {
        /// <summary>Windows のファイル名に使えない文字（動かす OS によらず同じにする）</summary>
        private static readonly char[] InvalidChars = "\\/:*?\"<>|".ToCharArray();

        private readonly Func<string, string, Task<string?>> _choose;
        private readonly Action<string> _open;

        /// <param name="choose">題と最初のファイル名を受けて、保存先を返す。［キャンセル］なら null</param>
        /// <param name="open">書いたファイルを既定のアプリで開く</param>
        public FileSaveApi(Func<string, string, Task<string?>> choose, Action<string> open)
        {
            _choose = choose ?? throw new ArgumentNullException(nameof(choose));
            _open = open ?? throw new ArgumentNullException(nameof(open));
        }

        async Task<SaveFileResponse> IFileSaveApi.SaveFileAsync(SaveFileRequest request)
        {
            var name = SafeFileName(request.FileName);
            if (name == "") throw new BusinessException("ファイル名を指定してください。", "fileName");
            byte[] content;
            try
            {
                content = Convert.FromBase64String(request.Content);
            }
            catch (FormatException ex)
            {
                throw new BridgeException(BridgeErrorCodes.InvalidParams, "content が Base64 ではありません", "content", ex);
            }

            var path = await _choose(request.Title == "" ? "名前を付けて保存" : request.Title, name).ConfigureAwait(false);
            if (path == null) return new SaveFileResponse { Path = null };
            try
            {
                File.WriteAllBytes(path, content);
                if (request.Open) _open(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is Win32Exception)
            {
                // 同じ名前のファイルを Excel で開いている、書けないフォルダ、開くアプリが無い など。文は OS のもの
                throw new BusinessException(ex.Message);
            }
            return new SaveFileResponse { Path = path };
        }

        /// <summary>ファイル名に使えない文字を _ にする（品番に / などが入っていても、ダイアログを出せるように）</summary>
        public static string SafeFileName(string fileName) =>
            new string(fileName.Trim().Select(c => c < ' ' || InvalidChars.Contains(c) ? '_' : c).ToArray());
    }
}

// 土台の機能の型は、アプリの型（SaveFileRequest など）と名前がぶつからないよう、別の名前空間に置く
namespace Cavo.BuiltIn
{
    /// <summary>土台の機能の契約。アプリの契約（TypeGen）には出ない。画面側の型は client/src/saveFile.ts に手で書いてある</summary>
    [BridgeApi("cavo")]
    public interface IFileSaveApi
    {
        Task<SaveFileResponse> SaveFileAsync(SaveFileRequest request);
    }

    public sealed class SaveFileRequest
    {
        /// <summary>「名前を付けて保存」の題。空なら「名前を付けて保存」</summary>
        public string Title { get; set; } = "";

        /// <summary>最初に出すファイル名（フォルダは含めない）</summary>
        public string FileName { get; set; } = "";

        /// <summary>中身（Base64）</summary>
        public string Content { get; set; } = "";

        /// <summary>書いた後に既定のアプリで開く</summary>
        public bool Open { get; set; }
    }

    public sealed class SaveFileResponse
    {
        /// <summary>書いた場所。［キャンセル］なら null（JSON には出ない）</summary>
        public string? Path { get; set; }
    }
}
