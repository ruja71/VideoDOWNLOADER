using System.IO;
using System.Net;
using System.Text.Json;

namespace VideoDownloader.UI.Services;

public sealed class BrowserIntegrationService : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly Func<string, bool, Task> _onUrlReceived;
    private CancellationTokenSource? _cts;

    public int Port { get; }

    public BrowserIntegrationService(Func<string, bool, Task> onUrlReceived, int port = 9876)
    {
        _onUrlReceived = onUrlReceived;
        Port = port;
    }

    public void Start()
    {
        if (_cts is not null) return;
        _cts = new CancellationTokenSource();

        _listener.Prefixes.Add($"http://localhost:{Port}/");
        try
        {
            _listener.Start();
            _ = ListenAsync(_cts.Token);
        }
        catch
        {
        }
    }

    public void Stop()
    {
        _cts?.Cancel();
        try { _listener.Stop(); } catch { }
        _cts = null;
    }

    private async Task ListenAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            HttpListenerContext? ctx = null;
            try
            {
                ctx = await _listener.GetContextAsync().WaitAsync(ct);

                var url = ctx.Request.QueryString["url"];
                var audio = ctx.Request.QueryString["audio"] == "1";
                var statusCode = 200;
                string responseText;

                if (!string.IsNullOrWhiteSpace(url))
                {
                    await _onUrlReceived(url, audio);
                    responseText = "{\"success\":true}";
                }
                else
                {
                    responseText = "{\"success\":false,\"error\":\"Missing url parameter\"}";
                    statusCode = 400;
                }

                ctx.Response.StatusCode = statusCode;
                ctx.Response.ContentType = "application/json";
                var buffer = System.Text.Encoding.UTF8.GetBytes(responseText);
                ctx.Response.ContentLength64 = buffer.Length;
                await ctx.Response.OutputStream.WriteAsync(buffer, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (HttpListenerException) { break; }
            catch (ObjectDisposedException) { break; }
            finally
            {
                try { ctx?.Response.OutputStream.Close(); } catch { }
            }
        }
    }

    public void Dispose()
    {
        Stop();
        ((IDisposable)_listener).Dispose();
    }
}
