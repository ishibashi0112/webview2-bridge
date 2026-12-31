using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;

namespace ProtoBridge
{
    /// <summary>[BridgeApi] の付いた interface の 1 メソッド。振り分け（Dispatcher）と型生成（TypeGen）の両方が使う</summary>
    public sealed class ApiMethod
    {
        private ApiMethod(string apiName, MethodInfo info)
        {
            Info = info;
            ApiName = apiName;
            Name = ContractType.ToJsonName(TrimAsync(info.Name));

            var place = $"{info.DeclaringType!.Name}.{info.Name}";
            var parameters = info.GetParameters();
            if (parameters.Length > 1) throw new ContractException($"{place} の引数は 1 つにまとめてください（クラスを 1 つ作る）");
            RequestType = parameters.FirstOrDefault()?.ParameterType;

            if (info.ReturnType.IsGenericType && info.ReturnType.GetGenericTypeDefinition() == typeof(Task<>))
            {
                ResponseType = info.ReturnType.GetGenericArguments()[0];
            }
            else if (info.ReturnType != typeof(Task))
            {
                throw new ContractException($"{place} は Task か Task<T> を返してください");
            }

            try
            {
                var visited = new HashSet<Type>();
                if (RequestType != null)
                {
                    var request = ContractType.Of(RequestType);
                    if (request.Kind != ContractKind.Object) throw new ContractException("引数は自作のクラスにしてください");
                    request.Validate(visited);
                }
                if (ResponseType != null) ContractType.Of(ResponseType).Validate(visited);
            }
            catch (ContractException ex)
            {
                throw new ContractException($"{place}: {ex.Message}");
            }
        }

        public MethodInfo Info { get; }

        /// <summary>[BridgeApi] の名前（"parts"）</summary>
        public string ApiName { get; }

        /// <summary>画面側のメソッド名。末尾の Async は取る（SearchAsync → "search"）</summary>
        public string Name { get; }

        /// <summary>通信で使う名前（"parts.search"）。HTTP では /parts/search になる</summary>
        public string FullName => $"{ApiName}.{Name}";

        /// <summary>引数の型。無ければ null</summary>
        public Type? RequestType { get; }

        /// <summary>Task&lt;T&gt; の T。Task だけなら null</summary>
        public Type? ResponseType { get; }

        public static IReadOnlyList<ApiMethod> FromInterface(Type api)
        {
            var name = api.GetCustomAttribute<BridgeApiAttribute>()?.Name ?? throw new ContractException($"{api.Name} に [BridgeApi] がありません");
            var methods = api.GetMethods().OrderBy(m => m.MetadataToken).Select(m => new ApiMethod(name, m)).ToList();
            var duplicate = methods.GroupBy(m => m.Name).FirstOrDefault(g => g.Count() > 1);
            if (duplicate != null) throw new ContractException($"{api.Name} に同じ名前のメソッドが 2 つあります: {duplicate.Key}");
            return methods;
        }

        /// <summary>契約のアセンブリにある API の interface をすべて探す</summary>
        public static IReadOnlyList<Type> FindInterfaces(Assembly contract) =>
            contract.GetExportedTypes()
                .Where(t => t.IsInterface && t.IsDefined(typeof(BridgeApiAttribute), false))
                .OrderBy(t => t.FullName, StringComparer.Ordinal)
                .ToList();

        private static string TrimAsync(string name) =>
            name.EndsWith("Async", StringComparison.Ordinal) && name.Length > 5 ? name.Substring(0, name.Length - 5) : name;
    }
}
