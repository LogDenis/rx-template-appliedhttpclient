using AppliedHttpClient.Infastructure;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace AppliedHttpClient.Tests
{
  /// <summary>
  /// Тесты опций выполнения: таймаут, отмена, ретраи, переадресации, cookies, логирование.
  /// </summary>
  public class OptionsTests
  {
    [Fact]
    public void Timeout_Expires_ThrowsAppliedException()
    {
      using (var server = new TestServer(ctx =>
      {
        Thread.Sleep(3000);
        TestServer.WriteResponse(ctx, 200, "too late");
      }))
      {
        var ex = Assert.Throws<AppliedException>(() =>
          AppliedHttpClient.Get(server.Url()).Timeout(TimeSpan.FromMilliseconds(300)).Send());

        // Синхронная обертка Send() пробрасывает AppliedException, внутри — транспортная ошибка таймаута.
        Assert.Null(ex.StatusCode);
        Assert.True(ex.InnerException is HttpRequestException
          || ex.InnerException is OperationCanceledException,
          $"Неожиданный внутренний тип: {ex.InnerException?.GetType()}");
      }
    }

    [Fact]
    public async Task Timeout_Expires_Async_ThrowsAppliedException()
    {
      using (var server = new TestServer(ctx =>
      {
        Thread.Sleep(3000);
        TestServer.WriteResponse(ctx, 200, "too late");
      }))
      {
        var applied = await Assert.ThrowsAsync<AppliedException>(() =>
          AppliedHttpClient.Get(server.Url())
            .Timeout(TimeSpan.FromMilliseconds(300))
            .SendAsync());

        Assert.Null(applied.StatusCode);
        Assert.True(applied.InnerException is HttpRequestException
          || applied.InnerException is OperationCanceledException,
          $"Неожиданный внутренний тип: {applied.InnerException?.GetType()}");
      }
    }

    [Fact]
    public async Task CancellationToken_Cancelled_Throws()
    {
      using (var server = new TestServer(ctx =>
      {
        Thread.Sleep(5000);
        TestServer.WriteResponse(ctx, 200, "late");
      }))
      {
        using (var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300)))
        {
          await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            AppliedHttpClient.Get(server.Url()).SendAsync(cts.Token));
        }
      }
    }

    [Fact]
    public async Task Retries_TransportError_RetriesUntilSuccess()
    {
      // Первый запрос уходит на закрытый порт (ошибка соединения невозможна для retry-теста,
      // поэтому используем сервер, который "падает" по количеству попыток через 500).
      int calls = 0;

      using (var server = new TestServer(ctx =>
      {
        calls++;
        if (calls < 3)
        {
          TestServer.WriteResponse(ctx, 500, "fail");
        }
        else
        {
          TestServer.WriteResponse(ctx, 200, "finally ok");
        }
      }))
      {
        var response = await AppliedHttpClient.Get(server.Url())
          .WithRetries(4, TimeSpan.FromMilliseconds(10))
          .SendAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("finally ok", response.ReadAsString());
        Assert.Equal(3, calls);
      }
    }

    [Fact]
    public async Task Retries_NotRetryableCode_StopsAfterFirstAttempt()
    {
      // 404 нет в RetryStatusCodes — повтор выполняться не должен.
      using (var server = new TestServer(ctx => TestServer.WriteResponse(ctx, 404, "missing")))
      {
        await Assert.ThrowsAsync<AppliedException>(async () =>
          await AppliedHttpClient.Get(server.Url()).WithRetries(3, TimeSpan.FromMilliseconds(10)).SendAsync());

        Assert.Equal(1, server.RequestCount);
      }
    }

    [Fact]
    public async Task Retries_Exhausted_ThrowsLastErrorCode()
    {
      using (var server = new TestServer(ctx => TestServer.WriteResponse(ctx, 503, "down")))
      {
        var ex = await Assert.ThrowsAsync<AppliedException>(async () =>
          await AppliedHttpClient.Get(server.Url()).WithRetries(2, TimeSpan.FromMilliseconds(10)).SendAsync());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ex.StatusCode);
        Assert.Equal("down", ex.ErrorBody);
        Assert.Equal(3, server.RequestCount); // 1 + 2 повтора
      }
    }

    [Fact]
    public async Task WithoutThrow_ResponseReturnedForError()
    {
      using (var server = new TestServer(ctx => TestServer.WriteResponse(ctx, 418, "teapot")))
      {
        var response = await AppliedHttpClient.Get(server.Url())
          .WithoutThrowOnNonSuccessStatusCode()
          .SendAsync();

        Assert.Equal((HttpStatusCode)418, response.StatusCode);
        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal("teapot", response.ReadAsString());
      }
    }

    [Fact]
    public async Task AutoRedirect_Follows302()
    {
      TestServer server = null;

      server = new TestServer(ctx =>
      {
        if (ctx.Request.Url.AbsolutePath == "/target")
        {
          TestServer.WriteResponse(ctx, 200, "arrived");
        }
        else
        {
          ctx.Response.RedirectLocation = server.Url("target");
          TestServer.WriteResponse(ctx, 302, "");
        }
      });

      using (server)
      {
        var response = await AppliedHttpClient.Get(server.Url("start")).SendAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("arrived", response.ReadAsString());
      }
    }

    [Fact]
    public async Task WithoutAutoRedirect_Returns302()
    {
      TestServer server = null;

      server = new TestServer(ctx =>
      {
        ctx.Response.RedirectLocation = server.Url("elsewhere");
        TestServer.WriteResponse(ctx, 302, "");
      });

      using (server)
      {
        var response = await AppliedHttpClient.Get(server.Url())
          .WithoutAutoRedirect()
          .WithoutThrowOnNonSuccessStatusCode()
          .SendAsync();

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(server.Url("elsewhere"), response.GetHeader("Location"));
        Assert.Equal(1, server.RequestCount);
      }
    }

    [Fact]
    public async Task Cookies_SavedInContainerAndExposedOnResponse()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 200, "ok", headers:
          new Dictionary<string, string> { { "Set-Cookie", "SID=abc123; Path=/" } })))
      {
        var container = new CookieContainer();

        using (var response = await AppliedHttpClient.Get(server.Url()).Cookies(container).SendAsync())
        {
          Assert.NotEmpty(response.Cookies);
          Assert.Equal("SID", response.Cookies[0].Name);
          Assert.Equal("abc123", response.Cookies[0].Value);
        }

        // Кука должна сохраниться в контейнере и отправиться в следующем запросе.
        string receivedCookie = null;

        using (var verifyServer = new TestServer(ctx =>
        {
          receivedCookie = ctx.Request.Headers["Cookie"];
          TestServer.WriteResponse(ctx, 200, "ok");
        }))
        {
          // Тот же host/port? Нет — новый сервер на другом порту, кука привязана к домену 127.0.0.1.
          using (await AppliedHttpClient.Get(verifyServer.Url()).Cookies(container).SendAsync())
          {
          }
        }

        Assert.Contains("SID=abc123", receivedCookie ?? string.Empty);
      }
    }

    [Fact]
    public async Task Logger_InvokedOnSuccess()
    {
      var logs = new List<string>();
      Action<string, string, int, TimeSpan, string> previous = AppliedDefaults.Logger;

      try
      {
        AppliedDefaults.Logger = (method, url, status, elapsed, error) =>
          logs.Add(string.Format("{0}|{1}|{2}", method, status, error ?? ""));

        using (var server = new TestServer(ctx => TestServer.WriteResponse(ctx, 200, "ok")))
        using (await AppliedHttpClient.Get(server.Url()).SendAsync())
        {
        }

        Assert.Single(logs);
        Assert.Contains("|200|", logs[0]);
        Assert.StartsWith("GET", logs[0]);
      }
      finally
      {
        AppliedDefaults.Logger = previous;
      }
    }

    [Fact]
    public async Task Logger_InvokedOnError()
    {
      var logs = new List<string>();
      Action<string, string, int, TimeSpan, string> previous = AppliedDefaults.Logger;

      try
      {
        AppliedDefaults.Logger = (method, url, status, elapsed, error) => logs.Add(method + "|" + status);

        using (var server = new TestServer(ctx => TestServer.WriteResponse(ctx, 500, "boom")))
        {
          await Assert.ThrowsAsync<AppliedException>(async () =>
            await AppliedHttpClient.Get(server.Url()).SendAsync());
        }

        Assert.Single(logs);
        Assert.Contains("|500", logs[0]);
      }
      finally
      {
        AppliedDefaults.Logger = previous;
      }
    }

    [Fact]
    public void WithRetries_Negative_Throws()
    {
      Assert.Throws<ArgumentOutOfRangeException>(() =>
        AppliedHttpClient.Get("http://example.com").WithRetries(-1));
    }

    [Fact]
    public void Proxy_Null_Throws()
    {
      Assert.Throws<ArgumentNullException>(() =>
        AppliedHttpClient.Get("http://example.com").Proxy((IWebProxy)null));
    }

    [Fact]
    public void Cookies_Null_Throws()
    {
      Assert.Throws<ArgumentNullException>(() =>
        AppliedHttpClient.Get("http://example.com").Cookies(null));
    }

    [Fact]
    public async Task SaveToFile_WritesBodyToDisk()
    {
      string path = Path.Combine(Path.GetTempPath(), "saved-" + Guid.NewGuid().ToString("N") + ".txt");

      try
      {
        using (var server = new TestServer(ctx =>
          TestServer.WriteResponse(ctx, 200, "binary-ish data", contentType: "application/octet-stream")))
        using (var response = await AppliedHttpClient.Get(server.Url()).SendAsync())
        {
          await response.SaveAsFileAsync(path);
        }

        Assert.Equal("binary-ish data", File.ReadAllText(path));
      }
      finally
      {
        if (File.Exists(path))
        {
          File.Delete(path);
        }
      }
    }

    [Fact]
    public async Task Response_ReadTwice_ReturnsSameContent()
    {
      using (var server = new TestServer(ctx => TestServer.WriteResponse(ctx, 200, "repeatable")))
      using (var response = await AppliedHttpClient.Get(server.Url()).SendAsync())
      {
        Assert.Equal("repeatable", await response.ReadAsStringAsync());
        Assert.Equal("repeatable", response.ReadAsString());
        Assert.Equal(10, response.ContentLength);
        Assert.Equal("repeatable", new StreamReader(response.Response).ReadToEnd());
      }
    }
  }
}
