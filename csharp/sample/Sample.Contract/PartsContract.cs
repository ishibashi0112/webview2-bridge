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

        /// <summary>全部品を棚卸する。途中の進み具合は stocktakeProgress で届く</summary>
        Task<StocktakeResponse> StocktakeAsync();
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

    public class StocktakeResponse
    {
        /// <summary>数えた部品の種類</summary>
        public int Count { get; set; }

        /// <summary>在庫金額の合計（円）</summary>
        public decimal TotalAmount { get; set; }
    }

    /// <summary>棚卸の進み具合</summary>
    [BridgeEvent("stocktakeProgress")]
    public class StocktakeProgress
    {
        /// <summary>0〜100</summary>
        public int Percent { get; set; }

        public string PartNo { get; set; } = "";
    }
}
