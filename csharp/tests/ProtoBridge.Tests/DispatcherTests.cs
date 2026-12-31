using Xunit;

namespace ProtoBridge.Tests;

public class DispatcherTests
{
    private readonly Dispatcher _dispatcher = new Dispatcher().Register(new EchoApi());

    [Theory]
    [InlineData("""{"jsonrpc":"2.0","id":"a-1","method":"echo.find","params":{"text":"X"}}""", """{"jsonrpc":"2.0","id":"a-1","result":{"partNo":"X","qty":0,"children":[]}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":7,"method":"echo.find"}""", """{"jsonrpc":"2.0","id":7,"result":null}""")]
    [InlineData("""{"jsonrpc":"2.0","id":7,"method":"echo.numbers"}""", """{"jsonrpc":"2.0","id":7,"result":[1,2]}""")]
    [InlineData("""{"jsonrpc":"2.0","id":7,"method":"echo.fail","params":{"text":"business"}}""", """{"jsonrpc":"2.0","id":7,"error":{"code":-32010,"message":"在庫が足りません","data":{"field":"qty"}}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":7,"method":"echo.fail","params":{"text":"later"}}""", """{"jsonrpc":"2.0","id":7,"error":{"code":-32010,"message":"後から失敗"}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":7,"method":"echo.nothing"}""", """{"jsonrpc":"2.0","id":7,"error":{"code":-32601,"message":"メソッドがありません: echo.nothing"}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":7}""", """{"jsonrpc":"2.0","id":7,"error":{"code":-32600,"message":"method がありません"}}""")]
    [InlineData("""{"jsonrpc":"2.0","method":"echo.numbers"}""", null)]
    public async Task Requests_Get_The_Expected_Response(string request, string? response) =>
        Assert.Equal(response, await _dispatcher.HandleAsync(request));

    [Fact]
    public async Task Broken_Json_Gets_An_Error_Instead_Of_An_Exception() =>
        Assert.Contains("\"id\":null,\"error\":{\"code\":-32700", await _dispatcher.HandleAsync("{"));

    [Fact]
    public async Task Wrong_Parameters_Name_The_Field()
    {
        var ex = await Assert.ThrowsAsync<BridgeException>(() => _dispatcher.InvokeAsync("echo.everything", """{"text":1}"""));
        Assert.Equal((BridgeErrorCodes.InvalidParams, "text"), (ex.Code, ex.Field));
    }

    [Fact]
    public async Task Unexpected_Exceptions_Are_Reported_But_Hidden_From_The_Screen()
    {
        Exception? reported = null;
        _dispatcher.UnhandledException += (_, ex) => reported = ex;
        var error = await Assert.ThrowsAsync<BridgeException>(() => _dispatcher.InvokeAsync("echo.fail", "{}"));
        Assert.Equal(BridgeErrorCodes.ServerError, error.Code);
        Assert.DoesNotContain("秘密", error.Message);
        Assert.IsType<InvalidOperationException>(reported);

        _dispatcher.IncludeExceptionDetails = true;
        error = await Assert.ThrowsAsync<BridgeException>(() => _dispatcher.InvokeAsync("echo.fail", "{}"));
        Assert.Contains("秘密", error.Message);
    }

    [Fact]
    public void Missing_Registrations_Are_Listed()
    {
        Assert.Empty(_dispatcher.FindMissingMethods(typeof(IEchoApi).Assembly));
        Assert.Equal(["echo.everything", "echo.find", "echo.numbers", "echo.fail"], new Dispatcher().FindMissingMethods(typeof(IEchoApi).Assembly));
    }

    [Fact]
    public void Notifications_Use_The_Event_Name()
    {
        Assert.Equal("""{"jsonrpc":"2.0","method":"event.ping","params":{"count":3}}""", Dispatcher.NotificationJson(new Ping { Count = 3 }));
        Assert.Throws<ContractException>(() => Dispatcher.NotificationJson(new Child()));
    }

    [Fact]
    public void Registering_Twice_Or_Without_An_Api_Fails()
    {
        Assert.Throws<ContractException>(() => _dispatcher.Register(new EchoApi()));
        Assert.Throws<ContractException>(() => _dispatcher.Register(new Child()));
    }
}
