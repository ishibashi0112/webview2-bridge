using System;

namespace ProtoBridge
{
    /// <summary>
    /// 画面から呼べる API の interface に付ける。Name は画面側の名前空間（bridge.parts.search の "parts"）。
    /// メソッドは Task / Task&lt;T&gt; を返し、引数は 0 個か、クラス 1 個。
    /// </summary>
    [AttributeUsage(AttributeTargets.Interface, Inherited = false)]
    public sealed class BridgeApiAttribute : Attribute
    {
        public BridgeApiAttribute(string name) => Name = name;

        public string Name { get; }
    }

    /// <summary>
    /// C# から画面へ送る通知のクラスに付ける。Name は画面側で購読する名前（bridge.on("stocktakeProgress", ...)）。
    /// 通知は進捗表示などの補助だけに使う。届かなくても業務が正しく終わるように作る。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class BridgeEventAttribute : Attribute
    {
        public BridgeEventAttribute(string name) => Name = name;

        public string Name { get; }
    }
}
