using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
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
            object? id = null;
            var hasId = true;
            try
            {
                var request = ParseRequest(requestJson);
                hasId = request.TryGetValue("id", out id);
                if (!request.TryGetValue("method", out var name) || !(name is string method))
                {
                    throw new BridgeException(BridgeErrorCodes.InvalidRequest, "method がありません");
                }
                request.TryGetValue("params", out var parameters);
                var result = await InvokeCoreAsync(method, parameters).ConfigureAwait(false);
                return hasId ? Envelope(id, "result", result) : null;
            }
            catch (BridgeException ex)
            {
                return hasId ? Envelope(id, "error", ErrorJson(ex)) : null;
            }
        }

        /// <summary>メソッドを 1 つ呼び、結果の JSON を返す（HTTP 用）。失敗は必ず BridgeException</summary>
        public async Task<string> InvokeAsync(string method, string parametersJson)
        {
            object? parameters;
            try
            {
                parameters = string.IsNullOrWhiteSpace(parametersJson) ? null : Json.Parse(parametersJson);
            }
            catch (JsonException ex)
            {
                throw new BridgeException(BridgeErrorCodes.ParseError, ex.Message, inner: ex);
            }
            return await InvokeCoreAsync(method, parameters).ConfigureAwait(false);
        }

        /// <summary>エラーの JSON。{ code, message, data: { field } }。HTTP では本文にそのまま使う</summary>
        public static string ErrorJson(BridgeException error)
        {
            var output = new StringBuilder("{\"code\":").Append(error.Code).Append(",\"message\":");
            Json.WriteString(output, error.Message);
            if (!string.IsNullOrEmpty(error.Field))
            {
                output.Append(",\"data\":{\"field\":");
                Json.WriteString(output, error.Field!);
                output.Append('}');
            }
            return output.Append('}').ToString();
        }

        /// <summary>画面への通知の JSON。payload のクラスに [BridgeEvent] が要る</summary>
        public static string NotificationJson<T>(T payload) where T : class
        {
            var name = typeof(T).GetCustomAttribute<BridgeEventAttribute>()?.Name
                ?? throw new ContractException($"{typeof(T).Name} に [BridgeEvent] がありません");
            var output = new StringBuilder("{\"jsonrpc\":\"2.0\",\"method\":");
            Json.WriteString(output, "event." + name);
            return output.Append(",\"params\":").Append(Json.Serialize(payload)).Append('}').ToString();
        }

        private async Task<string> InvokeCoreAsync(string method, object? parameters)
        {
            if (!_handlers.TryGetValue(method, out var handler))
            {
                throw new BridgeException(BridgeErrorCodes.MethodNotFound, $"メソッドがありません: {method}");
            }
            var request = handler.ReadRequest(parameters);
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

        private static Dictionary<string, object?> ParseRequest(string json)
        {
            try
            {
                return Json.Parse(json) as Dictionary<string, object?>
                    ?? throw new BridgeException(BridgeErrorCodes.InvalidRequest, "要求はオブジェクトにしてください");
            }
            catch (JsonException ex)
            {
                throw new BridgeException(BridgeErrorCodes.ParseError, ex.Message, inner: ex);
            }
        }

        private static string Envelope(object? id, string name, string json)
        {
            var output = new StringBuilder("{\"jsonrpc\":\"2.0\",\"id\":");
            if (id is string text) Json.WriteString(output, text);
            else output.Append(id is JsonNumber number ? number.Text : "null");
            return output.Append(",\"").Append(name).Append("\":").Append(json).Append('}').ToString();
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

            public object?[] ReadRequest(object? parameters)
            {
                if (_method.RequestType == null) return new object?[0];
                try
                {
                    // 引数を省略した呼び出しは {} として読む（全部省略できるクラスなら通る）
                    return new[] { Json.Read(parameters ?? new Dictionary<string, object?>(), _method.RequestType) };
                }
                catch (JsonException ex)
                {
                    throw new BridgeException(BridgeErrorCodes.InvalidParams, ex.Message, ex.Path, ex);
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
                return _taskResult == null ? "null" : Json.Write(_taskResult.GetValue(task), _method.ResponseType!);
            }
        }
    }
}
