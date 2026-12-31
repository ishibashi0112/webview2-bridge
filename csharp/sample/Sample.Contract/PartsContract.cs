using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ProtoBridge;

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

    public enum PartStatus
    {
        InStock,
        Low,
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
        public string? Keyword { get; set; }

        /// <summary>この状態だけに絞る</summary>
        public PartStatus? Status { get; set; }
    }

    public class SearchPartsResponse
    {
        public List<Part> Items { get; set; } = new List<Part>();
    }

    public class SavePartRequest
    {
        public string PartNo { get; set; } = "";

        public int Qty { get; set; }

        public string? Note { get; set; }
    }
}
