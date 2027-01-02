using System.Threading.Tasks;
using Cavo;

namespace Sample.Contract
{
    /// <summary>操作している人</summary>
    [BridgeApi("session")]
    public interface ISessionApi
    {
        /// <summary>この窓を使っている人を返す</summary>
        Task<SessionResponse> GetAsync();
    }

    public class SessionResponse
    {
        /// <summary>氏名</summary>
        public string UserName { get; set; } = "";
    }
}
