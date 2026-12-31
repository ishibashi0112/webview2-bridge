using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;

namespace ProtoBridge
{
    /// <summary>
    /// 画面からの呼び出しを、登録した C# の実装へ振り分ける。文字列を受けて文字列を返すだけで、WebView2 も HTTP も知らない。
    /// </summary>
    public sealed class Dispatcher
    {
        private const string UnhandledMessage = "処理中にエラーが起きました";

        private readonly Dictionary<string, Handler> _handlers = new Dictionary<string, Handler>(StringComparer.Ordinal);

        /// <summary>true なら想定外の例外のメッセージも画面へ返す。開発中だけ true にする</summary>
        public bool IncludeExceptionDetails { get; set; }

        /// <summary>想定外の例外が起きたときに呼ばれる（引数はメソッド名と例外）。ログはここで取る</summary>
        public event Action<string, Exception>? UnhandledException;

        /// <summary>[BridgeApi] の付いた interface の実装を登録する。例: dispatcher.Register(new PartsApi());</summary>
        public Dispatcher Register(object implementation)
        {
            if (implementation == null) throw new ArgumentNullException(nameof(implementation));
            var type = implementation.GetType();
            var apis = type.GetInterfaces().Where(t => t.IsDefined(typeof(BridgeApiAttribute), false)).ToList();
            if (apis.Count == 0) throw new ContractException($"{type.Name} は [BridgeApi] の付いた interface を実装していません");
            foreach (var method in apis.SelectMany(ApiMethod.FromInterface))
            {
                if (_handlers.ContainsKey(method.FullName)) throw new ContractException($"{method.FullName} は登録済みです");
                _handlers.Add(method.FullName, new Handler(method, implementation));
            }
            return this;
        }

        /// <summary>契約にあるのに登録していないメソッド。起動時に確かめると登録漏れに気づける</summary>
        public IReadOnlyList<string> FindMissingMethods(Assembly contract) =>
            ApiMethod.FindInterfaces(contract).SelectMany(ApiMethod.FromInterface).Select(m => m.FullName).Where(n => !_handlers.ContainsKey(n)).ToList();

        /// <summary>JSON-RPC 2.0 の要求を処理して応答を返す（WebView2 用）。例外は投げない。id の無い要求には null を返す</summary>
        public async Task<string?> HandleAsync(string requestJson)
        {
            var id = "null";
            var hasId = true;
            try
            {
                using var document = Parse(requestJson);
                var request = document.RootElement;
                if (request.ValueKind != JsonValueKind.Object) throw new BridgeException(BridgeErrorCodes.InvalidRequest, "要求はオブジェクトにしてください");
                hasId = request.TryGetProperty("id", out var idElement);
                if (idElement.ValueKind == JsonValueKind.String || idElement.ValueKind == JsonValueKind.Number) id = idElement.GetRawText();
                if (!request.TryGetProperty("method", out var method) || method.ValueKind != JsonValueKind.String)
                {
                    throw new BridgeException(BridgeErrorCodes.InvalidRequest, "method がありません");
                }
                var parameters = request.TryGetProperty("params", out var element) ? element.GetRawText() : "";
                var result = await InvokeAsync(method.GetString()!, parameters).ConfigureAwait(false);
                return hasId ? $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"result\":{result}}}" : null;
            }
            catch (BridgeException ex)
            {
                return hasId ? $"{{\"jsonrpc\":\"2.0\",\"id\":{id},\"error\":{ErrorJson(ex)}}}" : null;
            }
        }

        /// <summary>メソッドを 1 つ呼び、結果の JSON を返す（HTTP 用）。失敗は必ず BridgeException</summary>
        public async Task<string> InvokeAsync(string method, string parametersJson)
        {
            if (!_handlers.TryGetValue(method, out var handler))
            {
                throw new BridgeException(BridgeErrorCodes.MethodNotFound, $"メソッドがありません: {method}");
            }
            var request = handler.ReadRequest(parametersJson);
            try
            {
                return await handler.InvokeAsync(request).ConfigureAwait(false);
            }
            catch (BridgeException)
            {
                throw;
            }
            catch (Exception ex)
            {
                UnhandledException?.Invoke(method, ex);
                var message = IncludeExceptionDetails ? $"{ex.GetType().Name}: {ex.Message}" : UnhandledMessage;
                throw new BridgeException(BridgeErrorCodes.ServerError, message, inner: ex);
            }
        }

        /// <summary>エラーの JSON。{ code, message, data: { field } }。HTTP では本文にそのまま使う</summary>
        public static string ErrorJson(BridgeException error)
        {
            var data = string.IsNullOrEmpty(error.Field) ? "" : $",\"data\":{{\"field\":{Json.Serialize(error.Field)}}}";
            return $"{{\"code\":{error.Code},\"message\":{Json.Serialize(error.Message)}{data}}}";
        }

        /// <summary>画面への通知の JSON。payload のクラスに [BridgeEvent] が要る</summary>
        public static string NotificationJson<T>(T payload) where T : class
        {
            var name = typeof(T).GetCustomAttribute<BridgeEventAttribute>()?.Name
                ?? throw new ContractException($"{typeof(T).Name} に [BridgeEvent] がありません");
            return $"{{\"jsonrpc\":\"2.0\",\"method\":{Json.Serialize("event." + name)},\"params\":{Json.Serialize(payload)}}}";
        }

        private static JsonDocument Parse(string json)
        {
            try
            {
                return JsonDocument.Parse(json);
            }
            catch (JsonException ex)
            {
                throw new BridgeException(BridgeErrorCodes.ParseError, $"JSON が正しくありません: {ex.Message}", inner: ex);
            }
        }

        private sealed class Handler
        {
            private readonly ApiMethod _method;
            private readonly object _implementation;
            private readonly PropertyInfo? _taskResult;

            public Handler(ApiMethod method, object implementation)
            {
                _method = method;
                _implementation = implementation;
                _taskResult = method.ResponseType == null ? null : method.Info.ReturnType.GetProperty("Result");
            }

            public object?[] ReadRequest(string json)
            {
                if (_method.RequestType == null) return new object?[0];
                try
                {
                    // 引数を省略した呼び出しは {} として読む（全部省略できるクラスなら通る）
                    return new object?[] { Json.Deserialize(string.IsNullOrWhiteSpace(json) ? "{}" : json, _method.RequestType) };
                }
                catch (JsonException ex)
                {
                    // Path は "$.items[0].qty" の形。必須の値が無いときは、それを持つはずのオブジェクトを指す
                    var field = ex.Path?.TrimStart('$').TrimStart('.');
                    throw new BridgeException(BridgeErrorCodes.InvalidParams, $"要求が契約と合いません: {ex.Message}", field, ex);
                }
            }

            public async Task<string> InvokeAsync(object?[] arguments)
            {
                Task task;
                try
                {
                    task = (Task)_method.Info.Invoke(_implementation, arguments)!;
                }
                catch (TargetInvocationException ex) when (ex.InnerException != null)
                {
                    // async でない実装が直接投げた例外。包みを外して元の例外として扱う
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                    throw;
                }
                await task.ConfigureAwait(false);
                return _taskResult == null ? "null" : Json.Serialize(_taskResult.GetValue(task), _method.ResponseType!);
            }
        }
    }
}
