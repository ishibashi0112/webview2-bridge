using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ProtoBridge
{
    /// <summary>JSON が壊れている、または契約の型に合わない</summary>
    public sealed class JsonException : Exception
    {
        public JsonException(string message, string path = "") : base(path.Length == 0 ? message : $"{path}: {message}") => Path = path;

        /// <summary>合わなかった場所（例: "items[0].qty"）。JSON 自体が壊れているときは空</summary>
        public string Path { get; }
    }

    /// <summary>
    /// 契約の型（ContractType）専用の小さな JSON。何でも読み書きできる汎用品ではない。
    ///   Parse … 文字列 → 素の値（null / bool / string / JsonNumber / List / Dictionary）
    ///   Read  … 素の値 → 契約のクラス。必須の値が無い・型が違うときは場所つきの JsonException
    ///   Write … 契約のクラス → 文字列。null のプロパティは出さない
    /// </summary>
    public static class Json
    {
        /// <summary>入れ子の上限。壊れた入力や循環参照で StackOverflow（プロセスごと落ちる）にしないため</summary>
        internal const int MaxDepth = 64;

        /// <summary>JavaScript の number が正確に表せる整数の上限（2^53 - 1）</summary>
        private const long MaxSafeInteger = 9007199254740991;

        public static T Deserialize<T>(string json) => (T)Read(Parse(json), typeof(T))!;

        public static string Serialize<T>(T value) => Write(value, typeof(T));

        public static object? Parse(string json) => new JsonParser(json).ParseDocument();

        // ---------------------------------------------------------------- 素の値 → 契約の型

        public static object? Read(object? value, Type type) => Read(value, ContractType.Of(type), "");

        private static object Read(object? value, ContractType type, string path)
        {
            if (value == null) throw new JsonException("値が必要です", path);
            switch (type.Kind)
            {
                case ContractKind.String:
                    return value as string ?? throw Mismatch("文字列", path);
                case ContractKind.Boolean:
                    return value is bool ? value : throw Mismatch("true / false", path);
                case ContractKind.Integer:
                case ContractKind.Number:
                    return ReadNumber(value as JsonNumber ?? throw Mismatch("数値", path), type.Type, path);
                case ContractKind.DateTime:
                    return ReadDateTime(value as string ?? throw Mismatch("日時の文字列", path), path);
                case ContractKind.Enum:
                    return ReadEnum(value as string ?? throw Mismatch("文字列", path), type.Type, path);
                case ContractKind.List:
                    return ReadList(value as List<object?> ?? throw Mismatch("配列", path), type, path);
                case ContractKind.Dictionary:
                    return ReadDictionary(value as Dictionary<string, object?> ?? throw Mismatch("オブジェクト", path), type, path);
                default:
                    return ReadObject(value as Dictionary<string, object?> ?? throw Mismatch("オブジェクト", path), type, path);
            }
        }

        private static JsonException Mismatch(string expected, string path) => new JsonException($"{expected}が必要です", path);

        private static object ReadNumber(JsonNumber number, Type type, string path)
        {
            if (type == typeof(double))
            {
                return number.TryToDouble(out var d) ? d : throw new JsonException($"大きすぎる数値です: {number}", path);
            }
            if (!decimal.TryParse(number.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var m))
            {
                throw new JsonException($"大きすぎる数値です: {number}", path);
            }
            if (type == typeof(decimal)) return m;
            if (m != decimal.Truncate(m)) throw new JsonException($"整数が必要です: {number}", path);
            if (type == typeof(int)) return m >= int.MinValue && m <= int.MaxValue ? (int)m : throw new JsonException($"大きすぎる整数です: {number}", path);
            return m >= long.MinValue && m <= long.MaxValue ? (long)m : throw new JsonException($"大きすぎる整数です: {number}", path);
        }

        /// <summary>
        /// 時差の付いた日時（画面の toISOString() は UTC）は、この PC の現地時刻に直す。付いていなければそのままの時刻。
        /// どちらで送られても C# 側では現地時刻として扱え、9 時間ずれたまま DB に入らない。
        /// </summary>
        private static object ReadDateTime(string text, string path)
        {
            // K は時差（Z / +09:00）で、無くてもよい。F は秒の小数で、無くてもよい
            string[] formats = { "yyyy-MM-dd", "yyyy-MM-ddTHH:mmK", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK" };
            if (!DateTime.TryParseExact(text, formats, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var value))
            {
                throw new JsonException($"日時は 2026-01-31 か 2026-01-31T09:00:00 の形にしてください: {text}", path);
            }
            return value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value;
        }

        private static object ReadEnum(string text, Type type, string path)
        {
            // Enum.Parse は "1" や "A, B" も通すので、名前と一致するときだけ使う
            if (Array.IndexOf(Enum.GetNames(type), text) < 0)
            {
                throw new JsonException($"{string.Join(" / ", Enum.GetNames(type))} のどれかが必要です: {text}", path);
            }
            return Enum.Parse(type, text);
        }

        private static object ReadList(List<object?> items, ContractType type, string path)
        {
            var element = ContractType.Of(type.Element!);
            var list = (IList)Activator.CreateInstance(type.Type)!;
            for (var i = 0; i < items.Count; i++) list.Add(Read(items[i], element, $"{path}[{i}]"));
            return list;
        }

        private static object ReadDictionary(Dictionary<string, object?> entries, ContractType type, string path)
        {
            var element = ContractType.Of(type.Element!);
            var dictionary = (IDictionary)Activator.CreateInstance(type.Type)!;
            foreach (var entry in entries) dictionary.Add(entry.Key, Read(entry.Value, element, Join(path, entry.Key)));
            return dictionary;
        }

        private static object ReadObject(Dictionary<string, object?> entries, ContractType type, string path)
        {
            var result = Activator.CreateInstance(type.Type)!;
            foreach (var property in type.Properties)
            {
                entries.TryGetValue(property.JsonName, out var value);
                // 省略できる値は、無い場合も null の場合も「なし」。契約に無い名前は読み飛ばす
                if (value == null && property.IsOptional) continue;
                property.Info.SetValue(result, Read(value, property.Type, Join(path, property.JsonName)));
            }
            return result;
        }

        private static string Join(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";

        // ---------------------------------------------------------------- 契約の型 → 文字列

        /// <summary>type は契約に書いた型。実際の値が派生クラスでも、契約に無いプロパティは出さない</summary>
        public static string Write(object? value, Type type)
        {
            if (value == null) return "null";
            var output = new StringBuilder();
            Write(output, value, ContractType.Of(type), "", 0);
            return output.ToString();
        }

        private static void Write(StringBuilder output, object? value, ContractType type, string path, int depth)
        {
            if (value == null) throw new JsonException($"null は返せません（契約の型は {type.Type.Name}）", path);
            if (depth > MaxDepth) throw new JsonException("入れ子が深すぎます（循環参照の可能性があります）", path);
            switch (type.Kind)
            {
                case ContractKind.String:
                    WriteString(output, (string)value);
                    break;
                case ContractKind.Boolean:
                    output.Append((bool)value ? "true" : "false");
                    break;
                case ContractKind.Integer:
                    var integer = Convert.ToInt64(value, CultureInfo.InvariantCulture);
                    if (integer > MaxSafeInteger || integer < -MaxSafeInteger)
                    {
                        throw new JsonException($"JavaScript で正確に扱えない大きさの整数です。string にしてください: {integer}", path);
                    }
                    output.Append(integer.ToString(CultureInfo.InvariantCulture));
                    break;
                case ContractKind.Number:
                    output.Append(value is decimal m ? m.ToString(CultureInfo.InvariantCulture) : FormatDouble((double)value, path));
                    break;
                case ContractKind.DateTime:
                    // DB から読んだ値（時差の情報なし）は 2026-01-31T09:00:00、DateTime.Now なら末尾に +09:00 が付く
                    output.Append('"').Append(((DateTime)value).ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture)).Append('"');
                    break;
                case ContractKind.Enum:
                    WriteString(output, Enum.GetName(type.Type, value) ?? throw new JsonException($"{type.Type.Name} に無い値です: {value}", path));
                    break;
                case ContractKind.List:
                    WriteList(output, (IList)value, type, path, depth);
                    break;
                case ContractKind.Dictionary:
                    WriteDictionary(output, (IDictionary)value, type, path, depth);
                    break;
                default:
                    WriteObject(output, value, type, path, depth);
                    break;
            }
        }

        private static void WriteList(StringBuilder output, IList items, ContractType type, string path, int depth)
        {
            var element = ContractType.Of(type.Element!);
            output.Append('[');
            for (var i = 0; i < items.Count; i++)
            {
                if (i > 0) output.Append(',');
                Write(output, items[i], element, $"{path}[{i}]", depth + 1);
            }
            output.Append(']');
        }

        private static void WriteDictionary(StringBuilder output, IDictionary entries, ContractType type, string path, int depth)
        {
            var element = ContractType.Of(type.Element!);
            var first = true;
            output.Append('{');
            foreach (DictionaryEntry entry in entries)
            {
                if (!first) output.Append(',');
                first = false;
                WriteString(output, (string)entry.Key);
                output.Append(':');
                Write(output, entry.Value, element, Join(path, (string)entry.Key), depth + 1);
            }
            output.Append('}');
        }

        private static void WriteObject(StringBuilder output, object value, ContractType type, string path, int depth)
        {
            var first = true;
            output.Append('{');
            foreach (var property in type.Properties)
            {
                var item = property.Info.GetValue(value);
                if (item == null && property.IsOptional) continue;
                if (!first) output.Append(',');
                first = false;
                WriteString(output, property.JsonName);
                output.Append(':');
                Write(output, item, property.Type, Join(path, property.JsonName), depth + 1);
            }
            output.Append('}');
        }

        private static string FormatDouble(double value, string path)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) throw new JsonException($"JSON にできない数値です: {value}", path);
            var text = value.ToString("R", CultureInfo.InvariantCulture);
            // .NET Framework の "R" は、まれに読み戻すと違う値になる。そのときだけ 17 桁で書く
            return double.Parse(text, CultureInfo.InvariantCulture) == value ? text : value.ToString("G17", CultureInfo.InvariantCulture);
        }

        internal static void WriteString(StringBuilder output, string value)
        {
            output.Append('"');
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                switch (c)
                {
                    case '"': output.Append("\\\""); break;
                    case '\\': output.Append("\\\\"); break;
                    case '\n': output.Append("\\n"); break;
                    case '\r': output.Append("\\r"); break;
                    case '\t': output.Append("\\t"); break;
                    default:
                        if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                        {
                            output.Append(c).Append(value[++i]); // 𠮷 や絵文字など、2 つで 1 文字のもの
                        }
                        else if (c < 0x20 || char.IsSurrogate(c))
                        {
                            output.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            output.Append(c);
                        }
                        break;
                }
            }
            output.Append('"');
        }
    }
}
