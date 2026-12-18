using AppliedHttpClient.Builder;
using AppliedHttpClient.Infastructure;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using Xunit;

namespace AppliedHttpClient.Tests
{
  /// <summary>
  /// Тесты аутентификации и тела запроса.
  /// </summary>
  public class AuthBodyTests
  {
    [Fact]
    public void Basic_SendsCorrectAuthorizationHeader()
    {
      string receivedAuth = null;

      using (var server = new TestServer(ctx =>
      {
        receivedAuth = ctx.Request.Headers["Authorization"];
        TestServer.WriteResponse(ctx, 200, "ok");
      }))
      using (AppliedHttpClient.Get(server.Url()).Basic("admin", "s3cret").Send())
      {
        Assert.Equal("Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("admin:s3cret")), receivedAuth);
      }
    }

    [Fact]
    public void Bearer_SendsCorrectAuthorizationHeader()
    {
      string receivedAuth = null;

      using (var server = new TestServer(ctx =>
      {
        receivedAuth = ctx.Request.Headers["Authorization"];
        TestServer.WriteResponse(ctx, 200, "ok");
      }))
      using (AppliedHttpClient.Get(server.Url()).Bearer("token123").Send())
      {
        Assert.Equal("Bearer token123", receivedAuth);
      }
    }

    [Fact]
    public void Ntlm_DoesNotThrowAndSucceeds()
    {
      using (var server = new TestServer(ctx => TestServer.WriteResponse(ctx, 200, "ok")))
      using (var response = AppliedHttpClient.Get(server.Url()).Ntlm("user", "pass", "DOMAIN").Send())
      {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
      }
    }

    [Fact]
    public void DefaultCredentials_RequestSucceeds()
    {
      using (var server = new TestServer(ctx => TestServer.WriteResponse(ctx, 200, "ok")))
      using (var response = AppliedHttpClient.Get(server.Url()).DefaultCredentials().Send())
      {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
      }
    }

    [Fact]
    public void BodyXml_SetsContentTypeAndBody()
    {
      string receivedBody = null;
      string receivedContentType = null;

      using (var server = new TestServer(ctx =>
      {
        receivedBody = TestServer.ReadBody(ctx);
        receivedContentType = ctx.Request.ContentType;
        TestServer.WriteResponse(ctx, 200, "ok");
      }))
      using (AppliedHttpClient.Post(server.Url())
        .BodyXml("<note><to>denis</to></note>")
        .Send())
      {
        Assert.Equal("<note><to>denis</to></note>", receivedBody);
        Assert.NotNull(receivedContentType);
        Assert.StartsWith("application/xml", receivedContentType);
      }
    }

    [Fact]
    public void BodyText_SendsPlainText()
    {
      string receivedBody = null;
      string receivedContentType = null;

      using (var server = new TestServer(ctx =>
      {
        receivedBody = TestServer.ReadBody(ctx);
        receivedContentType = ctx.Request.ContentType;
        TestServer.WriteResponse(ctx, 200, "ok");
      }))
      using (AppliedHttpClient.Post(server.Url()).BodyText("hello world").Send())
      {
        Assert.Equal("hello world", receivedBody);
        Assert.StartsWith("text/plain", receivedContentType);
      }
    }

    [Fact]
    public void BodyForm_UrlEncodesFields()
    {
      string receivedBody = null;
      string receivedContentType = null;

      using (var server = new TestServer(ctx =>
      {
        receivedBody = TestServer.ReadBody(ctx);
        receivedContentType = ctx.Request.ContentType;
        TestServer.WriteResponse(ctx, 200, "ok");
      }))
      using (AppliedHttpClient.Post(server.Url())
        .BodyForm(new Dictionary<string, string> { { "login", "a b" }, { "pwd", "x&y" } })
        .Send())
      {
        Assert.StartsWith("application/x-www-form-urlencoded", receivedContentType);
        Assert.Contains("login=a+b", receivedBody);
        Assert.Contains("pwd=x%26y", receivedBody);
      }
    }

    [Fact]
    public void BodyBytes_SendsRawPayload()
    {
      byte[] received = null;

      using (var server = new TestServer(ctx =>
      {
        using (var ms = new MemoryStream())
        {
          ctx.Request.InputStream.CopyTo(ms);
          received = ms.ToArray();
        }
        TestServer.WriteResponse(ctx, 200, "");
      }))
      using (AppliedHttpClient.Post(server.Url()).BodyBytes(new byte[] { 1, 2, 3, 250 }).Send())
      {
        Assert.Equal(new byte[] { 1, 2, 3, 250 }, received);
      }
    }

    [Fact]
    public void BodyStream_SendsStreamContent()
    {
      string receivedBody = null;

      using (var server = new TestServer(ctx =>
      {
        receivedBody = TestServer.ReadBody(ctx);
        TestServer.WriteResponse(ctx, 200, "ok");
      }))
      using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("streamed-payload")))
      using (AppliedHttpClient.Put(server.Url()).BodyStream(stream).Send())
      {
        Assert.Equal("streamed-payload", receivedBody);
      }
    }

    [Fact]
    public void Upload_SendsMultipartWithFileName()
    {
      string tempFile = Path.Combine(Path.GetTempPath(), "upload-test-" + Guid.NewGuid().ToString("N") + ".txt");
      File.WriteAllText(tempFile, "file-content-here");

      try
      {
        string receivedBody = null;
        string receivedContentType = null;

        using (var server = new TestServer(ctx =>
        {
          receivedBody = TestServer.ReadBody(ctx);
          receivedContentType = ctx.Request.ContentType;
          TestServer.WriteResponse(ctx, 200, "ok");
        }))
        using (AppliedHttpClient.Post(server.Url()).Upload(tempFile, "document").Send())
        {
          Assert.StartsWith("multipart/form-data", receivedContentType);
          Assert.Contains("name=\"document\"", receivedBody);
          Assert.Contains("filename=\"" + Path.GetFileName(tempFile) + "\"", receivedBody);
          Assert.Contains("file-content-here", receivedBody);
        }
      }
      finally
      {
        File.Delete(tempFile);
      }
    }

    [Fact]
    public void Upload_MultipleFiles()
    {
      string file1 = Path.Combine(Path.GetTempPath(), "up1-" + Guid.NewGuid().ToString("N") + ".bin");
      string file2 = Path.Combine(Path.GetTempPath(), "up2-" + Guid.NewGuid().ToString("N") + ".bin");
      File.WriteAllBytes(file1, new byte[] { 10, 11, 12 });
      File.WriteAllBytes(file2, new byte[] { 20, 21, 22 });

      try
      {
        string receivedBody = null;

        using (var server = new TestServer(ctx =>
        {
          receivedBody = TestServer.ReadBody(ctx);
          TestServer.WriteResponse(ctx, 200, "ok");
        }))
        using (AppliedHttpClient.Post(server.Url())
          .Upload(new List<KeyValuePair<string, string>>
          {
            new KeyValuePair<string, string>("first", file1),
            new KeyValuePair<string, string>("second", file2)
          })
          .Send())
        {
          Assert.Contains("name=\"first\"", receivedBody);
          Assert.Contains("name=\"second\"", receivedBody);
          Assert.Contains("filename=\"" + Path.GetFileName(file1) + "\"", receivedBody); // filename part
          Assert.Contains("filename=\"" + Path.GetFileName(file2) + "\"", receivedBody);
        }
      }
      finally
      {
        File.Delete(file1);
        File.Delete(file2);
      }
    }

    [Fact]
    public void Upload_FileNotFound_Throws()
    {
      Assert.Throws<FileNotFoundException>(() =>
        AppliedHttpClient.Post("http://127.0.0.1:1/").Upload("/definitely/not/here.bin", "field"));
    }

    [Fact]
    public void Get_BodyForbidden()
    {
      Assert.Throws<InvalidOperationException>(() =>
        AppliedHttpClient.Get("http://example.com").BodyJson("{}"));
    }

    [Fact]
    public void Head_BodyForbidden()
    {
      Assert.Throws<InvalidOperationException>(() =>
        AppliedHttpClient.Head("http://example.com").BodyText("x"));
    }

    [Fact]
    public void Header_ReplacesExistingValue()
    {
      string received = null;

      using (var server = new TestServer(ctx =>
      {
        received = ctx.Request.Headers["X-Custom"];
        TestServer.WriteResponse(ctx, 200, "ok");
      }))
      using (AppliedHttpClient.Get(server.Url())
        .Header("X-Custom", "first")
        .Header("X-Custom", "second")
        .Send())
      {
        Assert.Equal("second", received);
      }
    }

    [Fact]
    public void Headers_DictionaryAdded()
    {
      string a = null, b = null;

      using (var server = new TestServer(ctx =>
      {
        a = ctx.Request.Headers["X-A"];
        b = ctx.Request.Headers["X-B"];
        TestServer.WriteResponse(ctx, 200, "ok");
      }))
      using (AppliedHttpClient.Get(server.Url())
        .Headers(new Dictionary<string, string> { { "X-A", "1" }, { "X-B", "2" } })
        .Send())
      {
        Assert.Equal("1", a);
        Assert.Equal("2", b);
      }
    }

    [Fact]
    public void Query_MultipleParamsEncoded()
    {
      string receivedQuery = null;

      using (var server = new TestServer(ctx =>
      {
        receivedQuery = ctx.Request.Url.Query;
        TestServer.WriteResponse(ctx, 200, "ok");
      }))
      using (AppliedHttpClient.Get(server.Url("search"))
        .Query("q", "hello world")
        .Query("page", "2")
        .Send())
      {
        Assert.Contains("q=hello%20world", receivedQuery);
        Assert.Contains("page=2", receivedQuery);
      }
    }

    [Fact]
    public void UserAgent_DefaultSent()
    {
      string receivedUa = null;

      using (var server = new TestServer(ctx =>
      {
        receivedUa = ctx.Request.UserAgent;
        TestServer.WriteResponse(ctx, 200, "ok");
      }))
      using (AppliedHttpClient.Get(server.Url()).Send())
      {
        Assert.Equal(AppliedDefaults.UserAgent, receivedUa);
      }
    }

    [Fact]
    public void SendGeneric_SyncDeserializes()
    {
      using (var server = new TestServer(ctx =>
        TestServer.WriteResponse(ctx, 200, "{\"id\":9,\"name\":\"sync\"}")))
      {
        var item = AppliedHttpClient.Get(server.Url()).Send<Item>();
        Assert.Equal(9, item.Id);
        Assert.Equal("sync", item.Name);
      }
    }

    private sealed class Item
    {
      public int Id { get; set; }
      public string Name { get; set; }
    }
  }
}
