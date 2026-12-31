using System;
using System.Linq;
using ProtoBridge;
using Sample.Contract;

namespace Sample.Impl
{
    /// <summary>API の一覧。新しい API を作ったら、ここに 1 行足す。exe と Web サーバーの両方がこれを使う</summary>
    public static class Apis
    {
        public static void Register(Dispatcher dispatcher, SampleDatabase db, ICurrentUser user, IBridgeEmitter emitter)
        {
            dispatcher.Register(new SessionApi(user));
            dispatcher.Register(new PartsApi(db, user));
            dispatcher.Register(new StocktakeApi(db, emitter));

            var missing = dispatcher.FindMissingMethods(typeof(IPartsApi).Assembly);
            if (missing.Any()) throw new InvalidOperationException($"Apis.cs に登録していない API があります: {string.Join(", ", missing)}");
        }
    }
}
