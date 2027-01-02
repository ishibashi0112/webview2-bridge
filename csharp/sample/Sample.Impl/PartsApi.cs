using System;
using System.Linq;
using System.Threading.Tasks;
using Cavo;
using Sample.Contract;

namespace Sample.Impl
{
    public sealed class PartsApi : IPartsApi
    {
        private readonly SampleDatabase _db;
        private readonly ICurrentUser _user;

        public PartsApi(SampleDatabase db, ICurrentUser user)
        {
            _db = db;
            _user = user;
        }

        public Task<SearchPartsResponse> SearchAsync(SearchPartsRequest request)
        {
            var keyword = request.Keyword?.Trim() ?? "";
            var items = _db.Parts()
                .Where(p => Contains(p.PartNo, keyword) || Contains(p.Name, keyword))
                .Where(p => request.Status == null || p.Status == request.Status)
                .ToList();
            return Task.FromResult(new SearchPartsResponse { Items = items });
        }

        public Task<Part> SaveAsync(SavePartRequest request)
        {
            if (request.Qty < 0) throw new BusinessException("在庫数は 0 以上で入力してください", "qty");
            var saved = _db.UpdatePart(request.PartNo, part =>
            {
                if (part.UpdatedAt != request.UpdatedAt)
                {
                    throw new BusinessException($"開いた後に {part.UpdatedBy} さんが保存しています。閉じてから、もう一度選んでください", "updatedAt");
                }
                part.Qty = request.Qty;
                part.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note!.Trim();
                part.Status = StatusOf(request.Qty);
                part.UpdatedAt = DateTime.Now;
                part.UpdatedBy = _user.Current.Name; // 誰の操作かは画面から受け取らない。画面の値は書き換えられる
            });
            return Task.FromResult(saved ?? throw new BusinessException($"品番 {request.PartNo} は登録されていません", "partNo"));
        }

        internal static PartStatus StatusOf(int qty) => qty == 0 ? PartStatus.OutOfStock : qty < 20 ? PartStatus.Low : PartStatus.InStock;

        private static bool Contains(string text, string keyword) => text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
