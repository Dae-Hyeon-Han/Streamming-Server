using System.Net.WebSockets;
using OpenCvSharp;

namespace StreamingServer;

// 웹캠에서 프레임을 캡처해서 WebSocket으로 전송하는 핸들러
internal static class CameraStreamHandler
{
    // JPEG 압축 품질(0~100). LAN 환경이라 대역폭보다 지연이 우선이므로
    // 인코딩 자체가 빨리 끝나는 수준으로 설정
    private const int JpegQuality = 80;

    public static async Task HandleAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        // 연결될 때마다 카메라를 새로 열고, 연결이 끊기면 바로 해제한다.
        // 1:1 연결만 지원하므로 여러 클라이언트가 동시에 카메라를 점유할 걱정은 없다.
        using var capture = new VideoCapture(0);

        if (!capture.IsOpened())
        {
            Console.WriteLine("카메라를 열 수 없습니다.");
            await socket.CloseAsync(WebSocketCloseStatus.InternalServerError, "카메라 열기 실패", cancellationToken);
            return;
        }

        using var frame = new Mat();
        var encodingParams = new ImageEncodingParam[]
        {
            new(ImwriteFlags.JpegQuality, JpegQuality)
        };

        try
        {
            while (!cancellationToken.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                // Read()는 다음 프레임이 준비될 때까지 블로킹된다.
                // 즉 카메라 자체 FPS를 그대로 따라가게 되므로 별도의 프레임 제한(Delay)이 필요 없고,
                // 그만큼 송신 지연도 줄어든다.
                if (!capture.Read(frame) || frame.Empty())
                {
                    continue;
                }

                Cv2.ImEncode(".jpg", frame, out var jpegBytes, encodingParams);

                // 프레임 하나 = WebSocket 메시지 하나.
                // 클라이언트는 메시지를 수신한 순서대로 JPEG 디코딩만 하면 된다.
                await socket.SendAsync(
                    jpegBytes,
                    WebSocketMessageType.Binary,
                    endOfMessage: true,
                    cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // 서버 종료 또는 연결 취소에 의한 정상적인 흐름이므로 별도 처리 없음
        }
        catch (WebSocketException)
        {
            // 클라이언트가 비정상적으로 연결을 끊은 경우
            Console.WriteLine("클라이언트와의 연결이 끊어졌습니다.");
        }
        finally
        {
            Console.WriteLine("스트리밍을 종료하고 카메라를 해제합니다.");
        }
    }
}
