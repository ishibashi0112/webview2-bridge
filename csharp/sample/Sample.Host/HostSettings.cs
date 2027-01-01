namespace Sample.Host
{
    /// <summary>
    /// exe の隣の Sample.Host.settings.json。無ければ既定値で動く。書き方は Sample.Host.settings.example.json。
    /// 接続文字列などを書くことがあるので、リポジトリには入れない（.gitignore 済み）。読めないときの文は JsonSettings が出す。
    /// </summary>
    internal sealed class HostSettings
    {
        public const string FileName = "Sample.Host.settings.json";

        /// <summary>起動の引数に --user が無いときの利用者（見本だけ。本番の決め方は docs/launch.md）</summary>
        public string DefaultUser { get; set; } = "1001";
    }
}
