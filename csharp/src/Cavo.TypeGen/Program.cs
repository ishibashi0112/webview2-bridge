using System.Reflection;
using System.Text;
using Cavo;
using Cavo.TypeGen;

if (args.Length is not (2 or 4))
{
    Console.Error.WriteLine("使い方: Cavo.TypeGen <契約の DLL> <書き出す .ts> [<書き出す説明書の .md> <アプリのフォルダ>]");
    return 2;
}

var contractPath = Path.GetFullPath(args[0]);
try
{
    var contract = Assembly.LoadFrom(contractPath);
    var docs = DocComments.Load(Path.ChangeExtension(contractPath, ".xml"));
    Save(Path.GetFullPath(args[1]), TypeScriptWriter.Write(contract, docs));
    if (args.Length == 4)
    {
        var documentPath = Path.GetFullPath(args[2]);
        Save(documentPath, AppDocument.Write(contract, docs, Path.GetFullPath(args[3]), documentPath));
    }
    return 0;
}
catch (ContractException ex)
{
    // この形で書くと、dotnet build と、エディターのエラー一覧にビルドエラーとして出る
    Console.Error.WriteLine($"Cavo.TypeGen : error CAVO001: {ex.Message}");
    return 1;
}

static void Save(string path, string text)
{
    // 中身が同じなら触らない（Vite の再読込や git の差分を無駄に起こさない）
    if (File.Exists(path) && File.ReadAllText(path) == text) return;
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, text, new UTF8Encoding(false));
    Console.WriteLine($"Cavo.TypeGen -> {path}");
}
