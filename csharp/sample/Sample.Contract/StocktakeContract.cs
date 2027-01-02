using System.Threading.Tasks;
using Cavo;

namespace Sample.Contract
{
    /// <summary>棚卸</summary>
    [BridgeApi("stocktake")]
    public interface IStocktakeApi
    {
        /// <summary>全部品を数える。途中の進み具合は stocktakeProgress で届く</summary>
        Task<StocktakeResponse> RunAsync();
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

        /// <summary>今数えた部品の品番</summary>
        public string PartNo { get; set; } = "";
    }
}
