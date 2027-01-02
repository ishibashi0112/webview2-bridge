using System.Reflection;
using System.Text;

namespace Cavo.TypeGen;

/// <summary>
/// 契約と画面のソース → 人が読む説明書（Markdown 1 ファイル）。画面、処理、データの項目、通知、利用者に見せるエラーを並べる。
/// 説明の文は /// と /** */ から取るので、足りない説明はソースに書く。
/// </summary>
public static class AppDocument
{
    /// <param name="contract">契約のアセンブリ</param>
    /// <param name="docs">契約の /// コメント</param>
    /// <param name="appFolder">アプリのフォルダ。web/src/screens と、業務の処理の C# を読む</param>
    /// <param name="documentPath">書き出す場所。ソースへのリンクを作るのに使う</param>
    public static string Write(Assembly contract, DocComments docs, string appFolder, string documentPath)
    {
        var methods = ApiMethod.FindInterfaces(contract).SelectMany(ApiMethod.FromInterface).ToList();
        var events = TypeScriptWriter.FindEvents(contract);
        var screens = AppSources.FindScreens(appFolder);
        var errors = AppSources.FindErrors(appFolder);
        var types = new SharedTypes(methods, events.Select(e => e.Type));
        string Link(string path) => $"[{Path.GetFileName(path)}]({Path.GetRelativePath(Path.GetDirectoryName(documentPath)!, path).Replace('\\', '/')})";

        var output = new StringBuilder();
        var appName = contract.GetName().Name!;
        if (appName.EndsWith(".Contract", StringComparison.Ordinal)) appName = appName[..^".Contract".Length];
        output.Append($"""
            # {appName} の画面と処理

            このアプリにある画面と、画面から呼ぶ C# の処理の一覧です。ビルドのたびにソースから作り直すので、今のコードと食い違いません。
            このファイルは直さず、元のソースの説明（C# の `///`、画面の `/** */`）を直してビルドしてください。

            """);

        WriteScreens(output, screens, methods, events, docs, Link);
        WriteMethods(output, methods, screens, docs, types);
        WriteTypes(output, types, docs);
        WriteEvents(output, events, screens, docs, types);
        WriteErrors(output, errors, Link);
        return output.Replace("\r\n", "\n").ToString();
    }

    private static void WriteScreens(StringBuilder output, IReadOnlyList<AppScreen> screens, List<ApiMethod> methods, IReadOnlyList<(string Name, Type Type)> events, DocComments docs, Func<string, string> link)
    {
        if (screens.Count == 0) return;
        output.Append("\n## 画面\n\n画面（左）が、どの処理（右）を使うかの図です。\n\n```mermaid\nflowchart LR\n");
        foreach (var screen in screens)
        {
            var from = $"screen_{screen.Name.Replace('-', '_')}[\"{Label(screen.Title)}\"]";
            var apis = methods.Where(m => screen.Calls.Contains(m.FullName)).Select(m => m.ApiName).Distinct().ToList();
            if (apis.Count == 0) output.Append($"  {from}\n");
            foreach (var api in apis) output.Append($"  {from} --> api_{api}([\"{Label(ApiTitle(methods.First(m => m.ApiName == api), docs))}\"])\n");
        }
        output.Append("```\n");

        foreach (var screen in screens)
        {
            output.Append($"\n### {screen.Title}\n\n");
            if (screen.Summary != null) output.Append($"{Cell(screen.Summary)}\n\n");
            output.Append($"開くときの名前は `{screen.Name}`、ソースは {link(screen.Path)}{(screen.SpecPath == null ? "" : $"、画面の決まりは {link(screen.SpecPath)}")}。\n");
            var calls = methods.Where(m => screen.Calls.Contains(m.FullName)).Select(m => $"| {Ref(m.FullName)} | {Cell(docs.Of(m.Info))} |\n").ToList();
            var received = events.Where(e => screen.Events.Contains(e.Name)).Select(e => $"| {Ref(e.Name)}（通知） | {Cell(docs.Of(e.Type))} |\n").ToList();
            if (calls.Count + received.Count > 0) output.Append("\n| 使う処理 | すること |\n|---|---|\n").AppendJoin("", calls).AppendJoin("", received);
        }
    }

    private static void WriteMethods(StringBuilder output, List<ApiMethod> methods, IReadOnlyList<AppScreen> screens, DocComments docs, SharedTypes types)
    {
        output.Append("\n## 処理\n");
        foreach (var api in methods.GroupBy(m => m.ApiName))
        {
            var title = ApiTitle(api.First(), docs);
            output.Append($"\n### {title}（{api.Key}）\n");
            if (Cell(docs.Of(api.First().Info.DeclaringType!)) is { } text && text.Length > title.Length) output.Append($"\n{text}\n");
            foreach (var method in api)
            {
                output.Append($"\n#### {method.FullName}\n\n");
                if (docs.Of(method.Info) is { } summary) output.Append($"{Cell(summary)}\n\n");
                var users = screens.Where(s => s.Calls.Contains(method.FullName)).Select(s => s.Title).ToList();
                if (screens.Count > 0) output.Append($"使う画面: {(users.Count == 0 ? "なし" : string.Join("、", users))}\n\n");
                WriteValue(output, "渡す値", method.RequestType, docs, types);
                output.Append('\n');
                WriteValue(output, "返る値", method.ResponseType, docs, types);
            }
        }
    }

    private static void WriteValue(StringBuilder output, string title, Type? type, DocComments docs, SharedTypes types)
    {
        if (type == null) output.Append($"{title}: なし\n");
        else if (types.IsShared(type)) output.Append($"{title}: {TypeText(ContractType.Of(type))}\n");
        else
        {
            output.Append($"{title}:\n\n");
            WriteProperties(output, ContractType.Of(type), docs);
        }
    }

    private static void WriteProperties(StringBuilder output, ContractType type, DocComments docs)
    {
        if (type.Properties.Count == 0)
        {
            output.Append("項目はありません。\n");
            return;
        }
        output.Append("| 項目 | 説明 | 中身 |\n|---|---|---|\n");
        foreach (var property in type.Properties)
        {
            output.Append($"| `{property.JsonName}` | {Cell(docs.Of(property.Info))} | {TypeText(property.Type)}{(property.IsOptional ? "（省略できる）" : "")} |\n");
        }
    }

    private static void WriteTypes(StringBuilder output, SharedTypes types, DocComments docs)
    {
        if (types.All.Count == 0) return;
        output.Append("\n## データ\n\n上の処理でやりとりする値のうち、いくつかの所で使うものと、値の中に入るものです。\n");
        foreach (var type in types.All)
        {
            output.Append($"\n### {type.Type.Name}\n\n");
            if (docs.Of(type.Type) is { } summary) output.Append($"{Cell(summary)}\n\n");
            if (type.Kind == ContractKind.Enum)
            {
                output.Append("| 選べる値 | 説明 |\n|---|---|\n");
                foreach (var name in Enum.GetNames(type.Type)) output.Append($"| `{name}` | {Cell(docs.Of(type.Type.GetField(name)!))} |\n");
            }
            else WriteProperties(output, type, docs);
        }
    }

    private static void WriteEvents(StringBuilder output, IReadOnlyList<(string Name, Type Type)> events, IReadOnlyList<AppScreen> screens, DocComments docs, SharedTypes types)
    {
        if (events.Count == 0) return;
        output.Append("\n## 通知\n\nC# から画面へ届く知らせです。進み具合の表示などの補助だけに使います。\n");
        foreach (var (name, type) in events)
        {
            output.Append($"\n### {name}\n\n");
            if (docs.Of(type) is { } summary) output.Append($"{Cell(summary)}\n\n");
            var users = screens.Where(s => s.Events.Contains(name)).Select(s => s.Title).ToList();
            if (screens.Count > 0) output.Append($"受け取る画面: {(users.Count == 0 ? "なし" : string.Join("、", users))}\n\n");
            WriteValue(output, "届く値", type, docs, types);
        }
    }

    private static void WriteErrors(StringBuilder output, IReadOnlyList<AppError> errors, Func<string, string> link)
    {
        if (errors.Count == 0) return;
        output.Append("\n## 利用者に見せるエラー\n\n画面にそのまま出る文面です（C# の `BusinessException`）。`{ }` の中には、そのときの値が入ります。\n\n| 文面 | 入力欄 | 出している所 |\n|---|---|---|\n");
        foreach (var error in errors.Distinct())
        {
            output.Append($"| {(error.Message == null ? "（コードで組み立てている文面）" : Cell(error.Message))} | {(error.Field == null ? "" : $"`{error.Field}`")} | {link(error.Path)} |\n");
        }
    }

    /// <summary>見出しと図に出す名前。interface の説明の、最初の「。」か「（」の手前まで</summary>
    private static string ApiTitle(ApiMethod method, DocComments docs) =>
        Cell(docs.Of(method.Info.DeclaringType!)).Split('。', '（')[0] is { Length: > 0 } title ? title : method.ApiName;

    private static string TypeText(ContractType type) => type.Kind switch
    {
        ContractKind.String => "文字列",
        ContractKind.Boolean => "はい / いいえ",
        ContractKind.Integer => "整数",
        ContractKind.Number => "数値",
        ContractKind.DateTime => "日時",
        ContractKind.List => $"{TypeText(ContractType.Of(type.Element!))}の一覧".Replace(")の", ") の"),
        ContractKind.Dictionary => $"名前ごとの {TypeText(ContractType.Of(type.Element!))}",
        _ => Ref(type.Type.Name),
    };

    /// <summary>このファイルの見出しへのリンク。GitHub と VS Code は、見出しを小文字にして . を除いたものを行き先にする</summary>
    private static string Ref(string heading) => $"[{heading}](#{heading.Replace(".", "").ToLowerInvariant()})";

    /// <summary>図の箱に出す名前。Mermaid では " で囲むので、中の " は全角にする</summary>
    private static string Label(string text) => text.Replace('"', '”');

    /// <summary>表の 1 つのますに収める</summary>
    private static string Cell(string? text) => (text ?? "").Replace("|", "\\|").Replace("<", "&lt;").Replace("\r", "").Replace("\n", "<br>").Replace("。 ", "。").Trim();

    /// <summary>
    /// 「データ」の章に分けて書く型。enum と、ほかの型の中に入る型、2 か所以上で使う型。
    /// 1 つの処理だけで使う要求と応答は、その処理の所に項目を書く。
    /// </summary>
    private sealed class SharedTypes
    {
        private readonly Dictionary<Type, int> _uses = [];
        private readonly HashSet<Type> _nested = [];

        public SharedTypes(IEnumerable<ApiMethod> methods, IEnumerable<Type> events)
        {
            foreach (var type in methods.SelectMany(m => new[] { m.RequestType, m.ResponseType }).Concat(events).OfType<Type>()) Add(ContractType.Of(type), nested: false);
            All = _uses.Keys.Where(IsShared).Select(ContractType.Of).OrderBy(t => t.Type.Name, StringComparer.Ordinal).ToList();
        }

        public IReadOnlyList<ContractType> All { get; }

        public bool IsShared(Type type) => ContractType.Of(type).Kind != ContractKind.Object || _nested.Contains(type) || _uses[type] > 1;

        private void Add(ContractType type, bool nested)
        {
            if (type.Element != null) Add(ContractType.Of(type.Element), nested: true);
            if (type.Kind is not (ContractKind.Object or ContractKind.Enum)) return;
            if (nested) _nested.Add(type.Type);
            _uses[type.Type] = _uses.GetValueOrDefault(type.Type) + 1;
            if (_uses[type.Type] > 1 || type.Kind == ContractKind.Enum) return;
            foreach (var property in type.Properties) Add(property.Type, nested: true);
        }
    }
}
