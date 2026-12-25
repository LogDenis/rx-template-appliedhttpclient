using AppliedHttpClient.Enums;
using AppliedHttpClient.Infastructure;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using Xunit;

namespace AppliedHttpClient.Tests
{
  /// <summary>
  /// Тесты HTTP методов, фабрики запросов и вспомогательных API.
  /// </summary>
  public class MethodTests
  {
    private sealed class EchoRequest
    {
      public string Method { get; set; }
      public string Path { get; set; }
    }

    private static void Echo(HttpListenerContext ctx)
    {
      var payload = new EchoRequest
      {
        Method = ctx.Request.HttpMethod,
        Path = ctx.Request.Url.AbsolutePath
      };

      TestServer.WriteResponse(ctx, 200, JsonConvert.SerializeObject(payload));
    }

    [Theory]
    [InlineData("get", "GET")]
    [InlineData("post", "POST")]
    [InlineData("put", "PUT")]
    [InlineData("patch", "PATCH")]
    [InlineData("delete", "DELETE")]
    [InlineData("head", "HEAD")]
    [InlineData("options", "OPTIONS")]
    public async Task FacadeMethods_UseCorrectHttpVerb(string facade, string expected)
    {
      using (var server = new TestServer(Echo))
      {
        var builder = AppliedHttpClientFactory.Create(facade, server.Url("res"));

        if (facade == "head")
        {
          // HEAD без тела — просто проверяем статус.
          using (var response = await builder.SendAsync())
          {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
          }

          return;
        }

        var echo = await builder.SendAsync<EchoRequest>();
        Assert.Equal(expected, echo.Method);
        Assert.Equal("/res", echo.Path);
      }
    }

    [Fact]
    public async Task Send_StringMethod_Works()
    {
      using (var server = new TestServer(Echo))
      {
        var echo = await AppliedHttpClient.Send("PATCH", server.Url("x")).SendAsync<EchoRequest>();
        Assert.Equal("PATCH", echo.Method);
      }
    }

    [Fact]
    public async Task Request_EnumMethod_Works()
    {
      using (var server = new TestServer(Echo))
      {
        var echo = await AppliedHttpClient.Request(HttpMethod.Put, server.Url("y")).SendAsync<EchoRequest>();
        Assert.Equal("PUT", echo.Method);
      }
    }

    [Fact]
    public void Url_CombinesPaths()
    {
      Assert.Equal("http://host/api/items", AppliedHttpClient.Url("http://host/api/", "/items"));
      Assert.Equal("http://host/api", AppliedHttpClient.Url("http://host/api", ""));
      Assert.Equal("http://host/a/b", AppliedHttpClient.Url("http://host/a/", "b"));
    }

    [Fact]
    public void Url_EmptyBase_Throws()
    {
      Assert.Throws<ArgumentException>(() => AppliedHttpClient.Url("", "x"));
    }

    [Fact]
    public async Task StatusCodeValue_And_ReasonPhrase_Exposed()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 201, "created")))
      {
        using (var response = await AppliedHttpClient.Post(server.Url()).BodyText("x").SendAsync())
        {
          Assert.Equal(201, response.StatusCodeValue);
          Assert.True(response.IsSuccessStatusCode);
          Assert.NotNull(response.Version);
        }
      }
    }

    [Fact]
    public async Task EmptyBody_ResponseOk()
    {
      using (var server = new TestServer(ctx => TestServer.WriteResponse(ctx, 204, "")))
      using (var response = await AppliedHttpClient.Delete(server.Url())
        .WithoutThrowOnNonSuccessStatusCode().SendAsync())
      {
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, response.ContentLength);
        Assert.Equal("", await response.ReadAsStringAsync());
      }
    }

    [Fact]
    public async Task Unicode_RoundTrip()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 200, "{\"name\":\"Привет мир 🚀\"}", contentType: "application/json; charset=utf-8")))
      {
        var dto = await AppliedHttpClient.Get(server.Url()).SendAsync<NameDto>();
        Assert.Equal("Привет мир 🚀", dto.Name);
      }
    }

    [Fact]
    public void JsonProvider_Customizable()
    {
      Func<object, string> previousSerialize = JsonProvider.SerializeFunc;
      Func<string, Type, object> previousDeserialize = JsonProvider.DeserializeFunc;

      try
      {
        // Подменяем сериализатор на заглушку.
        JsonProvider.SerializeFunc = _ => "{\"stub\":true}";

        string receivedBody = null;

        using (var server = new TestServer(ctx =>
        {
          receivedBody = TestServer.ReadBody(ctx);
          TestServer.WriteResponse(ctx, 200, "ok");
        }))
        using (AppliedHttpClient.Post(server.Url()).BodyJson(new { real = "object" }).Send())
        {
        }

        Assert.Equal("{\"stub\":true}", receivedBody);
      }
      finally
      {
        JsonProvider.SerializeFunc = previousSerialize;
        JsonProvider.DeserializeFunc = previousDeserialize;
      }
    }

    [Fact]
    public async Task ConcurrentRequests_AllSucceed()
    {
      using (var server = new TestServer(Echo))
      {
        var tasks = new List<Task<EchoRequest>>();

        for (int i = 0; i < 20; i++)
        {
          tasks.Add(AppliedHttpClient.Get(server.Url("c" + i)).SendAsync<EchoRequest>());
        }

        var results = await Task.WhenAll(tasks);

        for (int i = 0; i < 20; i++)
        {
          Assert.Equal("/c" + i, results[i].Path);
        }
      }
    }

    private sealed class NameDto
    {
      public string Name { get; set; }
    }

    private static class AppliedHttpClientFactory
    {
      public static Builder.RequestBuilder Create(string facade, string url)
      {
        switch (facade)
        {
          case "get": return AppliedHttpClient.Get(url);
          case "post": return AppliedHttpClient.Post(url);
          case "put": return AppliedHttpClient.Put(url);
          case "patch": return AppliedHttpClient.Patch(url);
          case "delete": return AppliedHttpClient.Delete(url);
          case "head": return AppliedHttpClient.Head(url);
          case "options": return AppliedHttpClient.Options(url);
          default: throw new ArgumentException(facade);
        }
      }
    }
  }
}
