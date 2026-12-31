using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ProtoBridge;
using Sample.Contract;

namespace Sample.Impl
{
    /// <summary>
    /// 見本の実装。DB の代わりにメモリ上のデータを使う。
    /// 画面からの呼び出しは同時に来ることがあるので、共有のデータは lock で守る（DB を使うなら不要）。
    /// </summary>
    public sealed class PartsApi : IPartsApi
    {
        private readonly IBridgeEmitter _emitter;
        private readonly object _lock = new object();
        private readonly List<Part> _parts = SampleData();

        public PartsApi(IBridgeEmitter emitter) => _emitter = emitter;

        public Task<SearchPartsResponse> SearchAsync(SearchPartsRequest request)
        {
            var keyword = request.Keyword?.Trim() ?? "";
            lock (_lock)
            {
                var items = _parts
                    .Where(p => Contains(p.PartNo, keyword) || Contains(p.Name, keyword))
                    .Where(p => request.Status == null || p.Status == request.Status)
                    .Select(Copy)
                    .ToList();
                return Task.FromResult(new SearchPartsResponse { Items = items });
            }
        }

        public Task<Part> SaveAsync(SavePartRequest request)
        {
            if (request.Qty < 0) throw new BusinessException("在庫数は 0 以上で入力してください", "qty");
            lock (_lock)
            {
                var part = _parts.FirstOrDefault(p => p.PartNo == request.PartNo)
                    ?? throw new BusinessException($"品番 {request.PartNo} は登録されていません", "partNo");
                part.Qty = request.Qty;
                part.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note;
                part.Status = StatusOf(request.Qty);
                part.UpdatedAt = DateTime.Now;
                return Task.FromResult(Copy(part));
            }
        }

        public async Task<StocktakeResponse> StocktakeAsync()
        {
            List<Part> parts;
            lock (_lock) parts = _parts.Select(Copy).ToList();
            for (var i = 0; i < parts.Count; i++)
            {
                await Task.Delay(250); // 数えている時間の代わり
                _emitter.Emit(new StocktakeProgress { Percent = (i + 1) * 100 / parts.Count, PartNo = parts[i].PartNo });
            }
            return new StocktakeResponse { Count = parts.Count, TotalAmount = parts.Sum(p => p.Qty * p.UnitPrice) };
        }

        private static bool Contains(string text, string keyword) => text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;

        private static PartStatus StatusOf(int qty) => qty == 0 ? PartStatus.OutOfStock : qty < 20 ? PartStatus.Low : PartStatus.InStock;

        private static Part Copy(Part p) => new Part
        {
            PartNo = p.PartNo,
            Name = p.Name,
            Qty = p.Qty,
            UnitPrice = p.UnitPrice,
            Status = p.Status,
            Note = p.Note,
            UpdatedAt = p.UpdatedAt,
        };

        private static List<Part> SampleData()
        {
            Part New(string partNo, string name, int qty, decimal unitPrice, string? note = null) => new Part
            {
                PartNo = partNo,
                Name = name,
                Qty = qty,
                UnitPrice = unitPrice,
                Status = StatusOf(qty),
                Note = note,
                UpdatedAt = new DateTime(2026, 12, 1, 9, 0, 0),
            };
            return new List<Part>
            {
                New("BR-6204", "深溝玉軸受 6204", 128, 480m),
                New("BR-6305", "深溝玉軸受 6305", 14, 920.5m, "次回入荷 1 月中旬"),
                New("BT-M08-25", "六角ボルト M8×25", 2400, 12.8m),
                New("GS-P40", "O リング P40", 0, 65m, "代替品 P40-V あり"),
                New("SP-2230", "圧縮ばね 22×30", 57, 210m),
                New("VL-15A", "ボールバルブ 15A", 9, 3480m),
            };
        }
    }
}
