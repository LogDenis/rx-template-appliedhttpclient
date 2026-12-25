using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace AppliedHttpClient.Tests
{
  /// <summary>
  /// Локальный тестовый HTTP сервер на базе HttpListener.
  /// </summary>
  internal sealed class TestServer : IDisposable
  {
    private readonly HttpListener listener = new HttpListener();
    private readonly Thread thread;
    private int requestCount;

    public TestServer(Action<HttpListenerContext> handler)
    {
      var port = GetFreePort();
      Prefix = $"http://127.0.0.1:{port}/";
      listener.Prefixes.Add(Prefix);
      listener.Start();

      thread = new Thread(() =>
      {
        while (listener.IsListening)
        {
          HttpListenerContext context;
          try
          {
            context = listener.GetContext();
          }
          catch
          {
            return;
          }

          Interlocked.Increment(ref requestCount);

          try
          {
            handler(context);
          }
          catch (Exception ex)
          {
            Console.Error.WriteLine(ex);
          }
          finally
          {
            try { context.Response.Close(); } catch { }
          }
        }
      });
      thread.IsBackground = true;
      thread.Start();
    }

    public string Prefix { get; }

    public string Url(string path = "") => Prefix + path;

    public int RequestCount => requestCount;

    public static void WriteResponse(HttpListenerContext context, int statusCode, string body,
      string contentType = "application/json", IDictionary<string, string> headers = null)
    {
      context.Response.StatusCode = statusCode;
      context.Response.ContentType = contentType;

      if (headers != null)
      {
        foreach (var header in headers)
        {
          context.Response.AddHeader(header.Key, header.Value);
        }
      }

      var bytes = Encoding.UTF8.GetBytes(body ?? string.Empty);
      context.Response.ContentLength64 = bytes.Length;
      context.Response.OutputStream.Write(bytes, 0, bytes.Length);
    }

    public static string ReadBody(HttpListenerContext context)
    {
      using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
      {
        return reader.ReadToEnd();
      }
    }

    private static int GetFreePort()
    {
      var listener = new TcpListenerShim();
      return listener.Get();
    }

    private sealed class TcpListenerShim
    {
      public int Get()
      {
        var tcp = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        var port = ((IPEndPoint)tcp.LocalEndpoint).Port;
        tcp.Stop();
        return port;
      }
    }

    public void Dispose()
    {
      try { listener.Stop(); } catch { }
      try { listener.Close(); } catch { }
    }
  }
}
