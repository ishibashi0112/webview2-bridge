using System.Collections.Generic;
using System.Linq;

namespace Sample.Host
{
    /// <summary>
    /// 起動の引数: [画面の名前] [--user 利用者の番号]。どちらも省略できる。
    /// 番号は打ち替えられるので、そのまま本番に使わない（docs/launch.md）。
    /// </summary>
    internal sealed class LaunchArguments
    {
        private LaunchArguments(string screen, string? userId)
        {
            Screen = screen;
            UserId = userId;
        }

        /// <summary>空なら画面の一覧を開く</summary>
        public string Screen { get; }

        /// <summary>--user が無ければ null</summary>
        public string? UserId { get; }

        public static LaunchArguments Parse(IReadOnlyList<string> args)
        {
            var rest = args.ToList();
            string? userId = null;
            var option = rest.IndexOf("--user");
            if (option >= 0)
            {
                userId = rest.ElementAtOrDefault(option + 1) ?? "";
                rest = rest.Take(option).Concat(rest.Skip(option + 2)).ToList();
            }
            return new LaunchArguments(rest.FirstOrDefault() ?? "", userId);
        }
    }
}
