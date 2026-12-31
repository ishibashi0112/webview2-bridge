using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace ProtoBridge
{
    public enum ContractKind
    {
        String,
        Boolean,
        Integer,
        Number,
        DateTime,
        Enum,
        List,
        Dictionary,
        Object,
    }

    /// <summary>契約に書いた型が使えない形のときの例外。起動時と型生成時に、場所つきで知らせる</summary>
    public sealed class ContractException : Exception
    {
        public ContractException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// 契約に使える C# の型。JSON の読み書き（Json）と TypeScript の型生成（TypeGen）の両方がこれを見るので、
    /// 実際に流れる JSON と TypeScript の型は食い違わない。使える型を増やすときはここから直す。
    /// </summary>
    public sealed class ContractType
    {
        private static readonly ConcurrentDictionary<Type, ContractType> Cache = new ConcurrentDictionary<Type, ContractType>();

        private readonly Lazy<IReadOnlyList<ContractProperty>> _properties;

        private ContractType(Type type, ContractKind kind, Type? element = null)
        {
            Type = type;
            Kind = kind;
            Element = element;
            // 自分自身を子に持つクラス（木構造）で無限に再帰しないよう、使うときに調べる
            _properties = new Lazy<IReadOnlyList<ContractProperty>>(() => ReadProperties(type));
        }

        public Type Type { get; }

        public ContractKind Kind { get; }

        /// <summary>List / Dictionary の要素の型</summary>
        public Type? Element { get; }

        /// <summary>Object のプロパティ。基底クラスが先、あとは書いた順</summary>
        public IReadOnlyList<ContractProperty> Properties => _properties.Value;

        /// <summary>C# の名前 → JSON の名前。先頭の大文字の並びを小文字にする（PartNo → partNo、ID → id、URLPath → urlPath）</summary>
        public static string ToJsonName(string name)
        {
            var chars = name.ToCharArray();
            for (var i = 0; i < chars.Length && char.IsUpper(chars[i]); i++)
            {
                if (i > 0 && i + 1 < chars.Length && !char.IsUpper(chars[i + 1])) break;
                chars[i] = char.ToLowerInvariant(chars[i]);
            }
            return new string(chars);
        }

        public static ContractType Of(Type type) => Cache.GetOrAdd(type, Create);

        private static ContractType Create(Type type)
        {
            if (type == typeof(string)) return new ContractType(type, ContractKind.String);
            if (type == typeof(bool)) return new ContractType(type, ContractKind.Boolean);
            if (type == typeof(int) || type == typeof(long)) return new ContractType(type, ContractKind.Integer);
            if (type == typeof(double) || type == typeof(decimal)) return new ContractType(type, ContractKind.Number);
            if (type == typeof(DateTime)) return new ContractType(type, ContractKind.DateTime);
            if (type.IsEnum)
            {
                if (type.IsDefined(typeof(FlagsAttribute), false)) throw Unsupported(type, "[Flags] の enum は使えません");
                return new ContractType(type, ContractKind.Enum);
            }
            if (type.IsGenericType)
            {
                var definition = type.GetGenericTypeDefinition();
                var args = type.GetGenericArguments();
                if (definition == typeof(List<>)) return new ContractType(type, ContractKind.List, args[0]);
                if (definition == typeof(Dictionary<,>) && args[0] == typeof(string))
                {
                    return new ContractType(type, ContractKind.Dictionary, args[1]);
                }
                throw Unsupported(type, "使えるジェネリック型は List<T> と Dictionary<string, T> だけです");
            }
            if (type.IsClass && !type.IsAbstract && !type.IsArray && type.Namespace?.StartsWith("System", StringComparison.Ordinal) != true)
            {
                if (type.GetConstructor(Type.EmptyTypes) == null) throw Unsupported(type, "引数なしのコンストラクターが必要です");
                return new ContractType(type, ContractKind.Object);
            }
            throw Unsupported(type, "使えるのは string / bool / int / long / double / decimal / DateTime / enum / List<T> / Dictionary<string, T> / 自作のクラスです");
        }

        private static ContractException Unsupported(Type type, string reason) =>
            new ContractException($"契約に使えない型です: {type}。{reason}");

        private static IReadOnlyList<ContractProperty> ReadProperties(Type type)
        {
            var hierarchy = new List<Type>();
            for (var t = type; t != null && t != typeof(object); t = t.BaseType) hierarchy.Insert(0, t);

            var result = new List<ContractProperty>();
            foreach (var t in hierarchy)
            {
                var declared = t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                foreach (var info in declared.OrderBy(p => p.MetadataToken))
                {
                    var property = new ContractProperty(info);
                    if (result.Any(p => p.JsonName == property.JsonName))
                    {
                        throw new ContractException($"{type.Name} に JSON 名が同じプロパティが 2 つあります: {property.JsonName}");
                    }
                    result.Add(property);
                }
            }
            return result;
        }

        /// <summary>この型と、ここから辿れる型がすべて契約に使えるか確かめる。だめなら ContractException</summary>
        internal void Validate(HashSet<Type> visited)
        {
            if (!visited.Add(Type)) return;
            if (Element != null) Of(Element).Validate(visited);
            if (Kind != ContractKind.Object) return;
            foreach (var property in Properties)
            {
                try
                {
                    property.Type.Validate(visited);
                }
                catch (ContractException ex) when (!ex.Message.StartsWith("[", StringComparison.Ordinal))
                {
                    throw new ContractException($"[{Type.Name}.{property.Info.Name}] {ex.Message}");
                }
            }
        }
    }

    /// <summary>契約クラスの 1 プロパティ</summary>
    public sealed class ContractProperty
    {
        private readonly Lazy<ContractType> _type;

        internal ContractProperty(PropertyInfo info)
        {
            Info = info;
            JsonName = ContractType.ToJsonName(info.Name);
            if (info.GetIndexParameters().Length > 0 || info.GetGetMethod() == null || info.GetSetMethod() == null)
            {
                throw new ContractException(
                    $"{info.DeclaringType!.Name}.{info.Name} は {{ get; set; }} にしてください（画面とやり取りするクラスには計算プロパティを置けません）");
            }
            var underlying = Nullable.GetUnderlyingType(info.PropertyType);
            IsOptional = info.PropertyType.IsValueType ? underlying != null : IsNullableReference(info);
            _type = new Lazy<ContractType>(() => ContractType.Of(underlying ?? info.PropertyType));
        }

        public PropertyInfo Info { get; }

        public string JsonName { get; }

        /// <summary>C# の型に ? が付いているか。付いていれば JSON で省略でき、TypeScript では name?: T になる</summary>
        public bool IsOptional { get; }

        public ContractType Type => _type.Value;

        /// <summary>
        /// string? のような参照型の ? は実行時の型には残らず、コンパイラーが付ける属性に残る。
        /// 1 = null にならない、2 = null になりうる。プロパティに無ければ外側のクラスの既定値を見る。
        /// ジェネリック型では先頭がその型自身、2 つ目以降が型引数（全部同じ値なら 1 つに縮められる）。
        /// </summary>
        private static bool IsNullableReference(PropertyInfo info)
        {
            var flags = ReadFlags(info.CustomAttributes, "System.Runtime.CompilerServices.NullableAttribute");
            for (var t = info.DeclaringType; flags == null && t != null; t = t.DeclaringType)
            {
                flags = ReadFlags(t.CustomAttributes, "System.Runtime.CompilerServices.NullableContextAttribute");
            }
            var name = $"{info.DeclaringType!.Name}.{info.Name}";
            if (flags == null || flags[0] == 0)
            {
                throw new ContractException($"{name} が省略できるか判断できません。プロジェクトに <Nullable>enable</Nullable> を付けてください");
            }
            var elementIsNullable = flags.Length > 1 ? flags.Skip(1).Contains((byte)2) : flags[0] == 2 && HasReferenceArgument(info.PropertyType);
            if (elementIsNullable) throw new ContractException($"{name} の要素に ? は付けられません（List と Dictionary の要素は null にできません）");
            return flags[0] == 2;
        }

        private static bool HasReferenceArgument(Type type) =>
            type.IsGenericType && type.GetGenericArguments().Any(a => !a.IsValueType);

        private static byte[]? ReadFlags(IEnumerable<CustomAttributeData> attributes, string fullName)
        {
            var value = attributes.FirstOrDefault(a => a.AttributeType.FullName == fullName)?.ConstructorArguments[0].Value;
            if (value is IEnumerable<CustomAttributeTypedArgument> many) return many.Select(a => (byte)a.Value!).ToArray();
            return value is byte one ? new[] { one } : null;
        }
    }
}
