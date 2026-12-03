using StreamingServer;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// WebSocket 업그레이드 요청을 처리할 수 있도록 미들웨어 등록
app.UseWebSockets();

// 클라이언트는 ws://서버주소:5000/stream 으로 접속
// (소켓 IP를 직접 다루는 대신 API 엔드포인트처럼 URL로 접속하는 방식)
app.Map("/stream", async (HttpContext context) =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    await CameraStreamHandler.HandleAsync(socket, context.RequestAborted);
});

// 0.0.0.0으로 바인딩해서 같은 네트워크의 클라이언트(유니티 앱 등)가 접속 가능하도록 함
app.Run("http://0.0.0.0:5000");
