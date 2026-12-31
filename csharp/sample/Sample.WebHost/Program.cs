using ProtoBridge;
using Sample.Impl;
using Sample.WebHost;

var app = WebApplication.CreateBuilder(args).Build();
var events = new SseEmitter();
var dispatcher = new Dispatcher { IncludeExceptionDetails = app.Environment.IsDevelopment() };
dispatcher.UnhandledException += (method, ex) => app.Logger.LogError(ex, "{Method}", method);

var db = new SampleDatabase();
var user = new FixedUser(db.FindUser("1001")!); // 見本なのでいつも同じ人。認証を足したら、HttpContext.User から読む ICurrentUser に替える
dispatcher.Register(new SessionApi(user));
dispatcher.Register(new PartsApi(db, user));
dispatcher.Register(new StocktakeApi(db, events));

// 画面側の httpTransport と対になる形: parts.search → POST /api/parts/search
app.MapPost("/api/{api}/{method}", async (string api, string method, HttpRequest request) =>
{
    try
    {
        // JSON だけを受ける。よそのサイトのフォームから、利用者の権限で勝手に呼ばれるのを防ぐ
        if (!request.HasJsonContentType()) throw new BridgeException(BridgeErrorCodes.InvalidRequest, "JSON で送ってください");
        var json = await new StreamReader(request.Body).ReadToEndAsync();
        return Results.Text(await dispatcher.InvokeAsync($"{api}.{method}", json), "application/json");
    }
    catch (BridgeException ex)
    {
        return Results.Text(Dispatcher.ErrorJson(ex), "application/json", statusCode: ex.Code switch
        {
            BridgeErrorCodes.ParseError or BridgeErrorCodes.InvalidRequest or BridgeErrorCodes.InvalidParams => 400,
            BridgeErrorCodes.MethodNotFound => 404,
            BridgeErrorCodes.Business => 422,
            _ => 500,
        });
    }
});

app.MapGet("/api/events", events.StreamAsync);

app.Run();
