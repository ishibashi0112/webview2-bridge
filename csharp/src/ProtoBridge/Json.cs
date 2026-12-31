using System;
using System.Collections;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace ProtoBridge
{
    /// <summary>
    /// JSON の読み書き。中身は Microsoft の System.Text.Json で、ここでは契約（ContractType）に合わせた設定だけをする。
    /// 必須の値が無い・型が違うときは JsonException になり、Path に場所が入る。
    /// </summary>
    public static class Json
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            RespectNullableAnnotations = true,
            // 既定では日本語が \uXXXX になる。HTML に埋め込む JSON ではないので、そのまま書く
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new JsonStringEnumConverter(null, allowIntegerValues: false), new LocalDateTimeConverter(), new SafeLongConverter() },
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { ApplyContract } },
        };

        public static string Serialize<T>(T value) => Serialize(value, typeof(T));

        /// <summary>type は契約に書いた型。実際の値が派生クラスでも、契約に無いプロパティは出さない</summary>
        public static string Serialize(object? value, Type type) => JsonSerializer.Serialize(value, type, Options);

        public static T Deserialize<T>(string json) => (T)Deserialize(json, typeof(T));

        public static object Deserialize(string json, Type type) =>
            JsonSerializer.Deserialize(json, type, Options) ?? throw new JsonException("null は受け取れません");

        /// <summary>省略できるのは ? の付いたプロパティだけ、という契約の決まりを System.Text.Json に伝える</summary>
        private static void ApplyContract(JsonTypeInfo typeInfo)
        {
            if (typeInfo.Kind != JsonTypeInfoKind.Object) return;
            var properties = ContractType.Of(typeInfo.Type).Properties.ToDictionary(p => p.JsonName);
            foreach (var json in typeInfo.Properties)
            {
                var property = properties[json.Name];
                json.IsRequired = !property.IsOptional;
                if (property.IsOptional) json.ShouldSerialize = (_, value) => value != null;
                if (property.Type.Element?.IsValueType != false) continue;

                // 要素の null は RespectNullableAnnotations の対象外なので、ここで止める
                var (get, set) = (json.Get!, json.Set!);
                json.Get = target => WithoutNullElements(get(target));
                json.Set = (target, value) => set(target, WithoutNullElements(value));
            }
        }

        private static object? WithoutNullElements(object? collection)
        {
            var elements = collection is IDictionary dictionary ? dictionary.Values : collection as IEnumerable;
            foreach (var element in elements ?? Array.Empty<object>())
            {
                if (element == null) throw new JsonException("List と Dictionary の要素は null にできません");
                if (!(element is string)) WithoutNullElements(element);
            }
            return collection;
        }

        /// <summary>
        /// 時差の付いた日時（画面の toISOString() は UTC）は、この PC の現地時刻に直す。付いていなければそのままの時刻。
        /// どちらで送られても C# 側では現地時刻として扱え、9 時間ずれたまま DB に入らない。
        /// </summary>
        private sealed class LocalDateTimeConverter : JsonConverter<DateTime>
        {
            public override DateTime Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            {
                var value = reader.GetDateTime();
                return value.Kind == DateTimeKind.Utc ? value.ToLocalTime() : value;
            }

            public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) => writer.WriteStringValue(value);
        }

        /// <summary>JavaScript の number が正確に表せない大きさの整数を、黙って丸めずにエラーにする</summary>
        private sealed class SafeLongConverter : JsonConverter<long>
        {
            private const long Max = 9007199254740991; // 2^53 - 1

            public override long Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => reader.GetInt64();

            public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options)
            {
                if (value > Max || value < -Max) throw new JsonException($"JavaScript で正確に扱えない大きさの整数です。string にしてください: {value}");
                writer.WriteNumberValue(value);
            }
        }
    }
}
