using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Cavo
{
    /// <summary>
    /// exe の隣に置く設定ファイル（JSON）を読む。// のコメントと最後の , を許し、項目の名前は大文字と小文字を区別しない。
    /// 読めないときは、何行目か、どう直すかを書いた StartupException を投げる。
    /// 手で書くファイルなので、書き間違いで exe が黙って終わらないようにするためのもの。
    /// </summary>
    public static class JsonSettings
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        /// <summary>JSON の文字列の中で、\ の後に書いてよい文字（\\ \" \/ \b \f \n \r \t \uXXXX）</summary>
        private static readonly Regex BadEscape = new Regex(@"\\(?![\\""/bfnrtu])", RegexOptions.CultureInvariant);

        /// <summary>ファイルが無ければ new T() を返す（すべて既定値で動く）</summary>
        /// <param name="path">設定ファイルの場所。exe の隣なら Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "名前.settings.json")</param>
        public static T Load<T>(string path) where T : class, new()
        {
            if (!File.Exists(path)) return new T();
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new StartupException($"設定ファイル {Path.GetFileName(path)} を開けません。\n\n場所: {path}\n{ex.Message}", ex);
            }
            return Parse<T>(text, path);
        }

        /// <summary>中身を読む。path は文に出すためだけに使う</summary>
        public static T Parse<T>(string text, string path) where T : class, new()
        {
            try
            {
                return JsonSerializer.Deserialize<T>(text, Options) ?? new T();
            }
            catch (JsonException ex)
            {
                throw new StartupException(Describe(ex, text, path), ex);
            }
        }

        private static string Describe(JsonException ex, string text, string path)
        {
            var name = Path.GetFileName(path);
            var lineIndex = ex.LineNumber is long n ? (int)n : -1;
            var line = lineIndex >= 0 ? text.Replace("\r\n", "\n").Split('\n').ElementAtOrDefault(lineIndex) : null;
            var where = line != null ? $"{lineIndex + 1} 行目" : null;

            string hint;
            if (line != null && BadEscape.IsMatch(line))
            {
                hint = "パスの \\ は \\\\ と 2 つ重ねて書きます（例: \"C:\\\\data\\\\app\"）。日本語の Windows では \\ が ¥ に見えます。";
            }
            else if (ex.Path is string jsonPath && jsonPath.Length > 1 && ex.Message.IndexOf("could not be converted", StringComparison.Ordinal) >= 0)
            {
                hint = $"項目 {jsonPath.TrimStart('$', '.')} の値の形が違います。数は \"\" で囲まない、true / false は小文字、などを確かめてください。";
            }
            else
            {
                hint = "文字は \" で囲み、項目の間は , で区切ります。{ } と [ ] の数が合っているかも確かめてください。";
            }

            var shown = line != null ? $"\n\n{where}: {Shorten(line.Trim())}" : "";
            var head = where != null ? $"設定ファイル {name} の {where}が読めません。" : $"設定ファイル {name} が読めません。";
            return $"{head}{shown}\n\n{hint}\n\n場所: {path}";
        }

        private static string Shorten(string line) => line.Length <= 120 ? line : line.Substring(0, 120) + "…";
    }
}
