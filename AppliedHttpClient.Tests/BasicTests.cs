using AppliedHttpClient.Infastructure;
using System;
using System.Collections.Generic;
using System.Net;
using Xunit;

namespace AppliedHttpClient.Tests
{
  public class BasicTests
  {
    private sealed class Item
    {
      public int Id { get; set; }
      public string Name { get; set; }
    }

    [Fact]
    public void Get_Sync_ReadsBodyAndHeaders()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 200, "{\"id\":1,\"name\":\"one\"}", headers:
          new Dictionary<string, string> { { "X-Test", "abc" } })))
      using (var response = AppliedHttpClient.Get(server.Url("items/1")).Send())
      {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal("abc", response.GetHeader("X-Test"));
        Assert.Equal("{\"id\":1,\"name\":\"one\"}", response.ReadAsString());
      }
    }

    [Fact]
    public void Get_JsonDeserializes()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 200, "{\"id\":42,\"name\":\"answer\"}")))
      using (var response = AppliedHttpClient.Get(server.Url()).Send())
      {
        var item = response.Json<Item>();
        Assert.Equal(42, item.Id);
        Assert.Equal("answer", item.Name);
      }
    }

    [Fact]
    public async System.Threading.Tasks.Task SendAsyncGeneric_Deserializes()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 200, "{\"id\":7,\"name\":\"x\"}")))
      {
        var item = await AppliedHttpClient.Get(server.Url()).SendAsync<Item>();
        Assert.Equal(7, item.Id);
      }
    }

    [Fact]
    public void Post_JsonBodyIsSentAndContentTypeSet()
    {
      string receivedBody = null;
      string receivedContentType = null;

      using (var server = new TestServer(ctx =>
      {
        receivedBody = TestServer.ReadBody(ctx);
        receivedContentType = ctx.Request.ContentType;
        TestServer.WriteResponse(ctx, 201, "{\"id\":1}");
      }))
      using (var response = AppliedHttpClient.Post(server.Url())
        .BodyJson(new Item { Id = 1, Name = "new" })
        .Send())
      {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(receivedBody);
        Assert.Contains("\"new\"", receivedBody);
        Assert.StartsWith("application/json", receivedContentType);
      }
    }

    [Fact]
    public void NonSuccessStatusCode_ThrowsWithStatusCodeAndErrorBody()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 404, "{\"error\":\"not found\"}")))
      {
        var ex = Assert.Throws<AppliedException>(() => AppliedHttpClient.Get(server.Url()).Send());
        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        Assert.Equal("{\"error\":\"not found\"}", ex.ErrorBody);
      }
    }

    [Fact]
    public void WithoutThrow_ReturnsErrorResponse()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 500, "oops", contentType: "text/plain")))
      using (var response = AppliedHttpClient.Get(server.Url())
        .WithoutThrowOnNonSuccessStatusCode()
        .Send())
      {
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal("oops", response.ReadAsString());
      }
    }

    [Fact]
    public void Retry_RetriesOnErrorStatusCodeThenSucceeds()
    {
      TestServer server = null;
      server = new TestServer(ctx =>
      {
        if (server.RequestCount <= 2)
        {
          TestServer.WriteResponse(ctx, 503, "busy");
        }
        else
        {
          TestServer.WriteResponse(ctx, 200, "ok", contentType: "text/plain");
        }
      });

      using (server)
      using (var response = AppliedHttpClient.Get(server.Url())
        .WithRetries(retries: 3, retryBaseDelay: TimeSpan.FromMilliseconds(10))
        .Send())
      {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, server.RequestCount);
      }
    }

    [Fact]
    public void Query_ParametersAreAppended()
    {
      string receivedQuery = null;

      using (var server = new TestServer(ctx =>
      {
        receivedQuery = ctx.Request.Url.Query;
        TestServer.WriteResponse(ctx, 200, "{}");
      }))
      using (AppliedHttpClient.Get(server.Url())
        .Query("userId", "1")
        .Query("page", "2")
        .Send())
      {
        Assert.Contains("userId=1", receivedQuery);
        Assert.Contains("page=2", receivedQuery);
      }
    }

    [Fact]
    public void Head_DoesNotReturnBody()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 200, "")))
      using (var response = AppliedHttpClient.Head(server.Url()).Send())
      {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
      }
    }

    [Fact]
    public void Url_CombinesBaseAndRelativePaths()
    {
      Assert.Equal("https://api.example.com/v1/posts",
        AppliedHttpClient.Url("https://api.example.com/v1/", "/posts"));
      Assert.Equal("https://api.example.com/v1",
        AppliedHttpClient.Url("https://api.example.com/v1", null));
    }
  }
}
