using System.Threading.Tasks;
using ProtoBridge;

namespace Sample.Contract
{
    /// <summary>ログインしている人</summary>
    [BridgeApi("session")]
    public interface ISessionApi
    {
        Task<SessionResponse> GetAsync();
    }

    public class SessionResponse
    {
        public string UserName { get; set; } = "";
    }
}
