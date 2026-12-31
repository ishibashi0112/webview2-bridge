namespace ProtoBridge
{
    /// <summary>C# から画面へ通知を送る口。実装は WebView2 用と Web サーバー用がそれぞれ持つ</summary>
    public interface IBridgeEmitter
    {
        /// <summary>[BridgeEvent] の付いたクラスを画面へ送る。どのスレッドから呼んでもよい</summary>
        void Emit<T>(T payload) where T : class;
    }
}
