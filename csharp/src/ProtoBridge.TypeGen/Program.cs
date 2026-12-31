using System.Reflection;
using System.Text;
using ProtoBridge;
using ProtoBridge.TypeGen;

if (args.Length != 2)
{
    Console.Error.WriteLine("使い方: ProtoBridge.TypeGen <契約の DLL> <書き出す .ts>");
    return 2;
}

var (contractPath, outputPath) = (Path.GetFullPath(args[0]), Path.GetFullPath(args[1]));
try
{
    var typescript = TypeScriptWriter.Write(Assembly.LoadFrom(contractPath), DocComments.Load(Path.ChangeExtension(contractPath, ".xml")));
    // 中身が同じなら触らない（Vite の再読込や git の差分を無駄に起こさない）
    if (File.Exists(outputPath) && File.ReadAllText(outputPath) == typescript) return 0;
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
    File.WriteAllText(outputPath, typescript, new UTF8Encoding(false));
    Console.WriteLine($"ProtoBridge.TypeGen -> {outputPath}");
    return 0;
}
catch (ContractException ex)
{
    // この形で書くと、dotnet build と Visual Studio のエラー一覧にビルドエラーとして出る
    Console.Error.WriteLine($"ProtoBridge.TypeGen : error BRIDGE001: {ex.Message}");
    return 1;
}
