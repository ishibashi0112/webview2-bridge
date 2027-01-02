using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cavo;

namespace Sample.Contract
{
    /// <summary>部品の在庫</summary>
    [BridgeApi("parts")]
    public interface IPartsApi
    {
        /// <summary>品番か品名の一部で探す。空なら全件</summary>
        Task<SearchPartsResponse> SearchAsync(SearchPartsRequest request);

        /// <summary>在庫数と備考を保存し、保存後の部品を返す</summary>
        Task<Part> SaveAsync(SavePartRequest request);
    }

    /// <summary>在庫の状態。在庫数から決まる</summary>
    public enum PartStatus
    {
        /// <summary>在庫あり（20 個以上）</summary>
        InStock,

        /// <summary>残りわずか（1〜19 個）</summary>
        Low,

        /// <summary>在庫切れ</summary>
        OutOfStock,
    }

    /// <summary>部品</summary>
    public class Part
    {
        /// <summary>品番</summary>
        public string PartNo { get; set; } = "";

        /// <summary>品名</summary>
        public string Name { get; set; } = "";

        /// <summary>在庫数</summary>
        public int Qty { get; set; }

        /// <summary>単価（円）</summary>
        public decimal UnitPrice { get; set; }

        /// <summary>在庫の状態</summary>
        public PartStatus Status { get; set; }

        /// <summary>備考</summary>
        public string? Note { get; set; }

        /// <summary>最終更新</summary>
        public DateTime UpdatedAt { get; set; }

        /// <summary>最終更新者</summary>
        public string UpdatedBy { get; set; } = "";
    }

    public class SearchPartsRequest
    {
        /// <summary>品番か品名の一部</summary>
        public string? Keyword { get; set; }

        /// <summary>この状態だけに絞る</summary>
        public PartStatus? Status { get; set; }
    }

    public class SearchPartsResponse
    {
        /// <summary>条件に合う部品</summary>
        public List<Part> Items { get; set; } = new List<Part>();
    }

    public class SavePartRequest
    {
        /// <summary>直す部品の品番</summary>
        public string PartNo { get; set; } = "";

        /// <summary>変更後の在庫数。0 以上</summary>
        public int Qty { get; set; }

        /// <summary>変更後の備考。前後の空白は取る。省略すると消す</summary>
        public string? Note { get; set; }

        /// <summary>画面で開いたときの最終更新。その後にほかの人が保存していたら、上書きせずにエラーにする</summary>
        public DateTime UpdatedAt { get; set; }
    }
}
