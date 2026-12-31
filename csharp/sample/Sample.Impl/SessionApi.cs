using System.Threading.Tasks;
using Sample.Contract;

namespace Sample.Impl
{
    public sealed class LoginUser
    {
        public LoginUser(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }
        public string Name { get; }
    }

    /// <summary>
    /// 誰の操作かを業務の処理に教える。exe では起動時に決まり、Web サーバーではリクエストごとに変わる。
    /// 業務の処理がこれだけを見ていれば、ログインの方式が変わっても直さずに済む。
    /// </summary>
    public interface ICurrentUser
    {
        LoginUser Current { get; }
    }

    /// <summary>ずっと同じ人。exe の窓 1 つにつき 1 つ作る</summary>
    public sealed class FixedUser : ICurrentUser
    {
        public FixedUser(LoginUser user) => Current = user;

        public LoginUser Current { get; }
    }

    public sealed class SessionApi : ISessionApi
    {
        private readonly ICurrentUser _user;

        public SessionApi(ICurrentUser user) => _user = user;

        public Task<SessionResponse> GetAsync() => Task.FromResult(new SessionResponse { UserName = _user.Current.Name });
    }
}
