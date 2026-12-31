using System;

namespace ProtoBridge
{
    /// <summary>画面へ返すエラーの番号。JSON-RPC 2.0 の標準 + アプリ用（-32000 以下）</summary>
    public static class BridgeErrorCodes
    {
        public const int ParseError = -32700;
        public const int InvalidRequest = -32600;
        public const int MethodNotFound = -32601;
        public const int InvalidParams = -32602;

        /// <summary>想定外の例外</summary>
        public const int ServerError = -32000;

        /// <summary>業務エラー。message をそのまま利用者に見せてよい</summary>
        public const int Business = -32010;
    }

    /// <summary>番号付きのエラーとして画面へ返る例外</summary>
    public class BridgeException : Exception
    {
        public BridgeException(int code, string message, string? field = null, Exception? inner = null)
            : base(message, inner)
        {
            Code = code;
            Field = field;
        }

        public int Code { get; }

        /// <summary>結び付く入力欄。要求の JSON 名（例: "partNo"、"items[0].qty"）</summary>
        public string? Field { get; }
    }

    /// <summary>
    /// 利用者に見せる業務エラー。例: throw new BusinessException("在庫が足りません", "qty");
    /// </summary>
    public sealed class BusinessException : BridgeException
    {
        public BusinessException(string message, string? field = null)
            : base(BridgeErrorCodes.Business, message, field)
        {
        }
    }
}
