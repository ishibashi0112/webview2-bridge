using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Cavo.TypeGen;

/// <summary>C# の /// コメント（summary）。画面側の型と、人が読む説明書の両方に写す</summary>
public sealed class DocComments
{
    private readonly Dictionary<string, string> _summaries;

    private DocComments(Dictionary<string, string> summaries) => _summaries = summaries;

    /// <summary>ビルド時に DLL の隣に出る XML を読む。無ければ説明なしで続ける</summary>
    public static DocComments Load(string xmlPath)
    {
        var members = File.Exists(xmlPath) ? XDocument.Load(xmlPath).Descendants("member") : [];
        return new DocComments(members
            .Where(m => m.Element("summary") != null)
            .ToDictionary(m => m.Attribute("name")!.Value, m => Regex.Replace(Text(m.Element("summary")!), @"\s+", " ").Trim()));
    }

    /// <summary>see cref="..." は最後の名前だけにする</summary>
    private static string Text(XElement summary) =>
        string.Concat(summary.Nodes().Select(n => n switch
        {
            XElement { IsEmpty: true } e => (e.Attribute("cref") ?? e.Attribute("name"))?.Value.Split('(')[0].Split('.', ':').Last(),
            XElement e => e.Value,
            _ => (n as XText)?.Value,
        }));

    public string? Of(Type type) => _summaries.GetValueOrDefault($"T:{type.FullName}");

    public string? Of(PropertyInfo property) => _summaries.GetValueOrDefault($"P:{property.DeclaringType!.FullName}.{property.Name}");

    /// <summary>enum の値</summary>
    public string? Of(FieldInfo field) => _summaries.GetValueOrDefault($"F:{field.DeclaringType!.FullName}.{field.Name}");

    public string? Of(MethodInfo method)
    {
        var parameters = string.Join(",", method.GetParameters().Select(p => p.ParameterType.FullName));
        return _summaries.GetValueOrDefault($"M:{method.DeclaringType!.FullName}.{method.Name}{(parameters.Length == 0 ? "" : $"({parameters})")}");
    }
}
