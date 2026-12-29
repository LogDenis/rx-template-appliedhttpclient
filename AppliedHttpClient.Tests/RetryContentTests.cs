// Тесты этого класса меняют глобальные настройки (AppliedDefaults), поэтому
// отключаем параллельный запуск тестов во всей сборке (это также стабилизирует
// существующие тесты, мутирующие AppliedDefaults.Logger и JsonProvider).
[assembly: CollectionBehavior(DisableTestParallelization = true)]

using AppliedHttpClient.Infastructure;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace AppliedHttpClient.Tests
{
  /// <summary>
  /// Регрессия: retry для запросов с телом и управление таймаутом.
  /// На старом коде HttpContent создавался один раз и освобождался вместе с
  /// HttpRequestMessage после первой попытки -> вторая попытка падала.
  /// </summary>
  public class RetryContentTests
  {
    [Fact]
    public async Task Post_WithRetries_ResendsSameJsonBody()
    {
      var bodies = new List<string>();

      using (var server = new TestServer(ctx =>
      {
        int call;
        lock (bodies)
        {
          bodies.Add(TestServer.ReadBody(ctx));
          call = bodies.Count;
        }
        TestServer.WriteResponse(ctx, call < 2 ? 500 : 200, call < 2 ? "fail" : "ok");
      }))
      {
        using (var response = await AppliedHttpClient.Post(server.Url())
          .BodyJson("{\"name\":\"retry-payload\"}")
          .WithRetries(2, TimeSpan.FromMilliseconds(10))
          .SendAsync())
        {
          Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        Assert.Equal(2, server.RequestCount);
        Assert.Equal(2, bodies.Count);
        Assert.All(bodies, b => Assert.Equal("{\"name\":\"retry-payload\"}", b));
      }
    }

    [Fact]
    public async Task Post_WithRetries_UploadResendsFile()
    {
      string tempFile = Path.Combine(Path.GetTempPath(), "retry-up-" + Guid.NewGuid().ToString("N") + ".txt");
      File.WriteAllText(tempFile, "file-content-for-retry");

      try
      {
        var bodies = new List<string>();

        using (var server = new TestServer(ctx =>
        {
          int call;
          lock (bodies)
          {
            bodies.Add(TestServer.ReadBody(ctx));
            call = bodies.Count;
          }
          TestServer.WriteResponse(ctx, call < 2 ? 503 : 200, call < 2 ? "down" : "ok");
        }))
        {
          using (await AppliedHttpClient.Post(server.Url())
            .Upload(tempFile, "document")
            .WithRetries(2, TimeSpan.FromMilliseconds(10))
            .SendAsync())
          {
          }

          Assert.Equal(2, server.RequestCount);
          Assert.Equal(2, bodies.Count);
          Assert.All(bodies, b => Assert.Contains("file-content-for-retry", b));
          Assert.All(bodies, b => Assert.Contains("name=\"document\"", b));
        }
      }
      finally
      {
        File.Delete(tempFile);
      }
    }

    [Fact]
    public async Task Put_WithRetries_SeekableStreamResendsFromStart()
    {
      var bodies = new List<string>();

      using (var server = new TestServer(ctx =>
      {
        int call;
        lock (bodies)
        {
          bodies.Add(TestServer.ReadBody(ctx));
          call = bodies.Count;
        }
        TestServer.WriteResponse(ctx, call < 2 ? 500 : 200, "x");
      }))
      using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("stream-retry-payload")))
      {
        using (await AppliedHttpClient.Put(server.Url())
          .BodyStream(stream)
          .WithRetries(2, TimeSpan.FromMilliseconds(10))
          .SendAsync())
        {
        }

        Assert.Equal(2, bodies.Count);
        Assert.All(bodies, b => Assert.Equal("stream-retry-payload", b));

        // Перематываемый поток принадлежит вызывающей стороне и не должен освобождаться библиотекой.
        Assert.True(stream.CanRead);
      }
    }

    [Fact]
    public async Task Post_WithRetries_NonSeekableStreamResendsBuffered()
    {
      var bodies = new List<string>();

      using (var server = new TestServer(ctx =>
      {
        int call;
        lock (bodies)
        {
          bodies.Add(TestServer.ReadBody(ctx));
          call = bodies.Count;
        }
        TestServer.WriteResponse(ctx, call < 2 ? 500 : 200, "x");
      }))
      using (var inner = new MemoryStream(Encoding.UTF8.GetBytes("nonseekable-retry-payload")))
      using (var stream = new NonSeekableStream(inner))
      {
        using (await AppliedHttpClient.Post(server.Url())
          .BodyStream(stream)
          .WithRetries(2, TimeSpan.FromMilliseconds(10))
          .SendAsync())
        {
        }

        Assert.Equal(2, bodies.Count);
        Assert.All(bodies, b => Assert.Equal("nonseekable-retry-payload", b));
      }
    }

    [Fact]
    public async Task Timeout_GlobalDefault_AppliedAtSendTime()
    {
      // Глобальный таймаут читается в момент отправки, а не фиксируется
      // при первом создании HttpClient (на старом коде — снапшот 3 минуты).
      TimeSpan previous = AppliedDefaults.Timeout;

      try
      {
        AppliedDefaults.Timeout = TimeSpan.FromMilliseconds(300);

        using (var server = new TestServer(ctx =>
        {
          Thread.Sleep(1200);
          TestServer.WriteResponse(ctx, 200, "too late");
        }))
        {
          var ex = await Assert.ThrowsAsync<AppliedException>(() =>
            AppliedHttpClient.Get(server.Url()).SendAsync());

          Assert.Null(ex.StatusCode);
          Assert.Contains("таймаут", ex.Message);
        }
      }
      finally
      {
        AppliedDefaults.Timeout = previous;
      }
    }

    [Fact]
    public async Task Timeout_PerRequest_CanExceedGlobalDefault()
    {
      // Таймаут запроса больше глобального: управляется через CTS, а не HttpClient.Timeout.
      TimeSpan previous = AppliedDefaults.Timeout;

      try
      {
        AppliedDefaults.Timeout = TimeSpan.FromMilliseconds(300);

        using (var server = new TestServer(ctx =>
        {
          Thread.Sleep(1000);
          TestServer.WriteResponse(ctx, 200, "in time");
        }))
        using (var response = await AppliedHttpClient.Get(server.Url())
          .Timeout(TimeSpan.FromSeconds(10))
          .SendAsync())
        {
          Assert.Equal(HttpStatusCode.OK, response.StatusCode);
          Assert.Equal("in time", response.ReadAsString());
        }
      }
      finally
      {
        AppliedDefaults.Timeout = previous;
      }
    }

    [Fact]
    public void Timeout_InvalidValue_Throws()
    {
      Assert.Throws<ArgumentOutOfRangeException>(() =>
        AppliedHttpClient.Get("http://example.com").Timeout(TimeSpan.Zero));
      Assert.Throws<ArgumentOutOfRangeException>(() =>
        AppliedHttpClient.Get("http://example.com").Timeout(TimeSpan.FromSeconds(-5)));

      // InfiniteTimeSpan разрешён (отключение таймаута).
      AppliedHttpClient.Get("http://example.com").Timeout(System.Threading.Timeout.InfiniteTimeSpan);
    }

    [Fact]
    public async Task HttpFacade_ShortName_Works()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 200, "{\"id\":5}")))
      {
        var item = await Http.Get(server.Url()).SendAsync<FacadeItem>();
        Assert.Equal(5, item.Id);
      }

      Assert.Equal("https://api.example.com/v1/posts/1",
        Http.Url("https://api.example.com/v1/", "/posts/1"));
    }

    private sealed class FacadeItem
    {
      public int Id { get; set; }
    }

    /// <summary>Поток без перемотки (CanSeek = false) для проверки буферизации при retry.</summary>
    private sealed class NonSeekableStream : Stream
    {
      private readonly Stream inner;

      public NonSeekableStream(Stream inner)
      {
        this.inner = inner;
      }

      public override bool CanRead => true;
      public override bool CanSeek => false;
      public override bool CanWrite => false;
      public override long Length => throw new NotSupportedException();
      public override long Position
      {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
      }

      public override void Flush() { }
      public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
      public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
      public override void SetLength(long value) => throw new NotSupportedException();
      public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
  }
}