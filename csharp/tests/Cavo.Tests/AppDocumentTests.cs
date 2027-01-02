using Cavo.TypeGen;
using Xunit;

namespace Cavo.Tests;

/// <summary>人が読む説明書。契約は TestContract.cs、画面と業務の処理は一時フォルダに書いたもの</summary>
public sealed class AppDocumentTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("cavo-doc-").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    private void Put(string path, string text)
    {
        var full = Path.Combine(_root, "app", path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private string Write()
    {
        var contract = typeof(IEchoApi).Assembly;
        return AppDocument.Write(contract, DocComments.Load(Path.ChangeExtension(contract.Location, ".xml")), Path.Combine(_root, "app"), Path.Combine(_root, "docs", "app.md"));
    }

    [Fact]
    public void 契約の説明と項目を表にする()
    {
        Put("readme.txt", "");
        var text = Write();
        Assert.Contains("### こだま（echo）\n\nこだま（テスト用）。受けた値を返す\n", text);
        Assert.Contains("#### echo.everything\n\nそのまま返す\n", text);
        Assert.Contains("| `optionalInt` |  | 整数（省略できる） |", text);
        Assert.Contains("| `children` |  | [Child](#child) の一覧 |", text);
        Assert.Contains("返る値: 整数の一覧\n", text);
        Assert.Contains("| `Red` | 赤 |", text);
        Assert.Contains("### ping\n", text);
        Assert.DoesNotContain("## 画面", text); // 画面の一覧が無いアプリ
    }

    [Fact]
    public void 画面が使う処理を_読み込む部品までたどって調べる()
    {
        Put("web/src/screens/index.ts", """
            export const screens = {
              // old: { title: "消した画面", load: () => import("./old/Old.tsx") },
              first: { title: "最初", load: () => import("./first/First.tsx") },
              "second-one": {
                title: "次",
                load: () => import("./second/Second.tsx"),
              },
            };
            """);
        Put("web/src/screens/first/First.tsx", """
            import { Part } from "../../shared/Part";
            import { bridge } from "../../bridge.ts";
            // bridge.echo.fail は呼ばない
            /**
             * 最初の画面。
             * 2 行目
             */
            export default function First() { bridge.echo.everything({}); bridge.nothing.here(); }
            """);
        Put("web/src/screens/second/Second.tsx", "export default function Second() { useEffect(() => bridge.on(\"ping\", show)); }");
        Put("web/src/screens/first/spec.md", "- FIRST-01 出す");
        Put("web/src/shared/Part.tsx", "export const Part = () => bridge.echo\n  .numbers();");
        Put("web/src/bridge.ts", "import \"./mock.ts\";");
        Put("web/src/mock.ts", "bridge.echo.find();");

        var screens = AppSources.FindScreens(Path.Combine(_root, "app"));
        Assert.Equal(["first", "second-one"], screens.Select(s => s.Name));
        Assert.Equal(["echo.everything", "echo.numbers", "nothing.here"], screens[0].Calls);
        Assert.Equal("最初の画面。 2 行目", screens[0].Summary);
        Assert.Equal(["ping"], screens[1].Events);

        var text = Write();
        Assert.Contains("screen_first[\"最初\"] --> api_echo([\"こだま\"])", text);
        Assert.Contains("ソースは [First.tsx](../app/web/src/screens/first/First.tsx)、画面の決まりは [spec.md](../app/web/src/screens/first/spec.md)。\n", text);
        Assert.Contains("[Second.tsx](../app/web/src/screens/second/Second.tsx)。\n", text);
        Assert.Contains("| [echo.numbers](#echonumbers) |", text);
        Assert.DoesNotContain("nothing.here", text); // 契約に無い名前は出さない
        Assert.Contains("受け取る画面: 次\n", text);
    }

    [Fact]
    public void 利用者に見せるエラーを文面と入力欄つきで並べる()
    {
        Put("App.Impl/A.cs", """
            throw new BusinessException("在庫が | 足りません\n確かめてください", "qty");
            throw new BusinessException($"{string.Join(", ", names)} は {n:N0} 件まで");
            throw new BusinessException(text);
            // throw new BusinessException("消した行");
            """);
        Put("App.Tests/T.cs", "new BusinessException(\"テスト\");");
        Put("App.Impl/obj/G.cs", "new BusinessException(\"生成物\");");

        var text = Write();
        Assert.EndsWith("""
            | 在庫が \\| 足りません<br>確かめてください | `qty` | [A.cs](../app/App.Impl/A.cs) |
            | {string.Join(", ", names)} は {n:N0} 件まで |  | [A.cs](../app/App.Impl/A.cs) |
            | （コードで組み立てている文面） |  | [A.cs](../app/App.Impl/A.cs) |

            """.Replace("\r\n", "\n").Replace("\\\\", "\\"), text);
    }
}
