using System;

namespace Cavo
{
    /// <summary>
    /// 窓を開けない理由を、利用者にそのまま見せる例外。設定ファイルの誤り、登録されていない利用者など。
    /// CavoApplication.CreateWindow から投げると、文がいちばん手前のダイアログに出て、エラーの記録にも残る。
    /// 文には、利用者か管理者が次に何をすればよいかを書く。パスワードや接続文字列は入れない。
    /// </summary>
    public sealed class StartupException : Exception
    {
        public StartupException(string message) : base(message)
        {
        }

        public StartupException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }
}
