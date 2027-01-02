using System.Text.RegularExpressions;

namespace Cavo.TypeGen;

/// <summary>画面の一覧（web/src/screens/index.ts）の 1 行と、その画面のコードから分かること</summary>
/// <param name="Name">開くときの名前（stock）</param>
/// <param name="Title">画面の題</param>
/// <param name="Summary">画面のコンポーネント（export default）の /** */</param>
/// <param name="Path">画面のファイル</param>
/// <param name="SpecPath">画面と同じフォルダの spec.md（画面の決まり）。無ければ null</param>
/// <param name="Calls">呼んでいる処理（parts.search）</param>
/// <param name="Events">受け取る通知</param>
public sealed record AppScreen(string Name, string Title, string? Summary, string Path, string? SpecPath, IReadOnlyCollection<string> Calls, IReadOnlyCollection<string> Events);

/// <summary>業務の処理に書かれた new BusinessException(文面, 入力欄)。文面が文字列で書かれていなければ Message は null</summary>
public sealed record AppError(string? Message, string? Field, string Path);

/// <summary>
/// 説明書（AppDocument）のために、画面と業務の処理のソースを読む。構文は解析せず、見本と同じ書き方だけを正規表現で拾う。
/// 拾えなくても説明書の行が減るだけで、ビルドは止めない。
/// </summary>
public static class AppSources
{
    /// <summary>web/src/screens/index.ts に書いた順の画面</summary>
    public static IReadOnlyList<AppScreen> FindScreens(string appFolder)
    {
        var index = Path.Combine(appFolder, "web", "src", "screens", "index.ts");
        if (!File.Exists(index)) return [];
        var rows = Regex.Matches(WithoutComments(File.ReadAllText(index)),
            """(?:["'](?<name>[^"']+)["']|(?<name>[\w-]+))\s*:\s*\{\s*title:\s*["'](?<title>[^"']*)["'][^}]*?import\(\s*["'](?<path>[^"']+)["']\s*\)""");
        return rows.Select(row => ReadScreen(row.Groups["name"].Value, row.Groups["title"].Value, Resolve(index, row.Groups["path"].Value))).OfType<AppScreen>().ToList();
    }

    private static AppScreen? ReadScreen(string name, string title, string? path)
    {
        if (path == null) return null;
        var calls = new SortedSet<string>(StringComparer.Ordinal);
        var events = new SortedSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>();
        var files = new Queue<string>([path]);
        while (files.TryDequeue(out var file))
        {
            // bridge.ts の先は通信路と仮のデータなので、画面が使っているものとして数えない
            if (!visited.Add(file) || Path.GetFileName(file) is "bridge.ts" or "bridge.generated.ts") continue;
            var code = WithoutComments(File.ReadAllText(file));
            foreach (Match m in Regex.Matches(code, @"\bbridge\s*\.\s*(\w+)\s*\.\s*(\w+)")) calls.Add($"{m.Groups[1].Value}.{m.Groups[2].Value}");
            foreach (Match m in Regex.Matches(code, """\bbridge\s*\.\s*on\(\s*["'](\w+)["']""")) events.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(code, """(?:\bfrom|\bimport|\bimport\()\s*["'](\.{1,2}/[^"']+)["']"""))
            {
                if (Resolve(file, m.Groups[1].Value) is { } next) files.Enqueue(next);
            }
        }
        var comment = Regex.Match(File.ReadAllText(path), @"/\*\*(?<text>(?:(?!\*/).)*)\*/\s*export\s+default\b", RegexOptions.Singleline);
        var summary = Regex.Replace(comment.Groups["text"].Value, @"\s*\n\s*\*?\s*|\s+", " ").Trim();
        var spec = Path.Combine(Path.GetDirectoryName(path)!, "spec.md");
        return new AppScreen(name, title, summary == "" ? null : summary, path, File.Exists(spec) ? spec : null, calls, events);
    }

    private static string? Resolve(string from, string import)
    {
        var path = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(from)!, import));
        return new[] { path, $"{path}.ts", $"{path}.tsx", Path.Combine(path, "index.ts"), Path.Combine(path, "index.tsx") }
            .FirstOrDefault(p => Path.GetExtension(p) is ".ts" or ".tsx" && File.Exists(p));
    }

    /// <summary>アプリの C#（テストは除く）にある業務エラー。ファイルの名前順、書いた順</summary>
    public static IReadOnlyList<AppError> FindErrors(string appFolder)
    {
        const string text = """(?<text>\$?"(?:[^"\\{]|\\.|\{\{|\{(?:[^{}"]|"(?:[^"\\]|\\.)*")*\})*")""";
        var pattern = $"""\bnew\s+BusinessException\(\s*(?:{text}\s*(?:,\s*(?:field:\s*)?"(?<field>[^"]*)"\s*)?\))?""";
        return Directory.EnumerateFiles(appFolder, "*.cs", SearchOption.AllDirectories)
            .Where(f => !Path.GetRelativePath(appFolder, f).Split(Path.DirectorySeparatorChar).Any(d => d is "bin" or "obj" or "node_modules" || d.EndsWith(".Tests", StringComparison.Ordinal)))
            .OrderBy(f => f.Replace('\\', '/'), StringComparer.Ordinal) // Windows と Mac で同じ順にする
            .SelectMany(f => Regex.Matches(WithoutComments(File.ReadAllText(f)), pattern).Select(m => new AppError(
                m.Groups["text"].Success ? Regex.Unescape(m.Groups["text"].Value.TrimStart('$')[1..^1]) : null,
                m.Groups["field"].Success ? m.Groups["field"].Value : null,
                f)))
            .ToList();
    }

    /// <summary>コメントの中の bridge.parts.search などを数えないため。文字列の中の // も消えるが、調べるものには影響しない</summary>
    private static string WithoutComments(string code) => Regex.Replace(code, @"/\*.*?\*/|(?<![:""'])//[^\n]*", "", RegexOptions.Singleline);
}
