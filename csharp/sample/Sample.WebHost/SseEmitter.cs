using System.Collections.Concurrent;
using System.Threading.Channels;
using ProtoBridge;

namespace Sample.WebHost;

/// <summary>
/// 通知を Server-Sent Events で送る。見本なので、つないでいる全員に同じ通知が届く。
/// 本番では、通知を頼んだ利用者だけに送る仕組みが要る。
/// </summary>
public sealed class SseEmitter : IBridgeEmitter
{
    private readonly ConcurrentDictionary<Channel<string>, bool> _clients = new();

    public void Emit<T>(T payload) where T : class
    {
        var json = Dispatcher.NotificationJson(payload);
        foreach (var client in _clients.Keys) client.Writer.TryWrite(json);
    }

    public async Task StreamAsync(HttpContext context)
    {
        var client = Channel.CreateBounded<string>(new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropOldest });
        _clients.TryAdd(client, true);
        try
        {
            context.Response.ContentType = "text/event-stream";
            await context.Response.Body.FlushAsync(context.RequestAborted);
            await foreach (var json in client.Reader.ReadAllAsync(context.RequestAborted))
            {
                await context.Response.WriteAsync($"data: {json}\n\n", context.RequestAborted);
                await context.Response.Body.FlushAsync(context.RequestAborted);
            }
        }
        catch (OperationCanceledException)
        {
            // 画面が閉じられた
        }
        finally
        {
            _clients.TryRemove(client, out _);
        }
    }
}
