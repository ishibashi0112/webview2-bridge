using System.Linq;
using System.Threading.Tasks;
using ProtoBridge;
using Sample.Contract;

namespace Sample.Impl
{
    public sealed class StocktakeApi : IStocktakeApi
    {
        private readonly SampleDatabase _db;
        private readonly IBridgeEmitter _emitter;

        public StocktakeApi(SampleDatabase db, IBridgeEmitter emitter)
        {
            _db = db;
            _emitter = emitter;
        }

        public async Task<StocktakeResponse> RunAsync()
        {
            var parts = _db.Parts();
            for (var i = 0; i < parts.Count; i++)
            {
                await Task.Delay(250); // 数えている時間の代わり
                _emitter.Emit(new StocktakeProgress { Percent = (i + 1) * 100 / parts.Count, PartNo = parts[i].PartNo });
            }
            return new StocktakeResponse { Count = parts.Count, TotalAmount = parts.Sum(p => p.Qty * p.UnitPrice) };
        }
    }
}
