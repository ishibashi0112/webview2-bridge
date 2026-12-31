using System.Collections.Generic;

namespace Sample.Host
{
    /// <summary>
    /// メニューから受け取る引数: 画面の名前 --user 社員番号
    ///
    /// 社員番号を打ち替えれば他人として開けるので、本番ではメニューが DB に書いた使い捨ての番号を渡し、
    /// ここで社員番号と引き換える形がよい。名前や権限は引数で受け取らず、DB から引く。
    /// </summary>
    internal sealed class LaunchArguments
    {
        private LaunchArguments(string screen, string userId)
        {
            Screen = screen;
            UserId = userId;
        }

        public string Screen { get; }
        public string UserId { get; }

        public static LaunchArguments? Parse(IReadOnlyList<string> args) =>
            args.Count == 3 && args[1] == "--user" ? new LaunchArguments(args[0], args[2]) : null;
    }
}
