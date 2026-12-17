using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AppliedHttpClientApp
{
  internal class Program
  {
    private class Post
    {
      public int id { get; set; }
      public int userId { get; set; }
      public string title { get; set; }
      public string body { get; set; }
    }

    static async Task Main(string[] args)
    {
      const string baseUrl = "https://jsonplaceholder.typicode.com";

      // Синхронный GET запрос с типизированным чтением JSON-ответа (Newtonsoft.Json).
      using (var response = AppliedHttpClient.AppliedHttpClient.Get($"{baseUrl}/posts/1")
        .Header("Accept", "application/json")
        .Send())
      {
        Console.WriteLine($"Status: {response.StatusCode}, Content-Type: {response.ContentType}");

        var post = response.Json<Post>();
        Console.WriteLine($"Post: id={post.id}, title={post.title}");
      }

      // Асинхронный GET запрос с параметрами строки запроса, таймаутом и повторными попытками.
      using (var response = await AppliedHttpClient.AppliedHttpClient.Get($"{baseUrl}/posts")
        .Query("userId", "1")
        .Timeout(30)
        .WithRetries(retries: 2)
        .SendAsync())
      {
        Console.WriteLine($"List status: {response.StatusCode}, length: {response.ContentLength} bytes");
      }

      // POST JSON - создание ресурса.
      using (var response = AppliedHttpClient.AppliedHttpClient.Post($"{baseUrl}/posts")
        .BodyJson("{\"title\": \"foo\", \"body\": \"bar\", \"userId\": 1}")
        .Send())
      {
        Console.WriteLine($"Created: {response.StatusCode}");
      }

      // PUT - изменение ресурса: BodyJson(object) сериализует объект через JsonProvider (Newtonsoft.Json).
      using (var response = AppliedHttpClient.AppliedHttpClient.Put($"{baseUrl}/posts/1")
        .BodyJson(new Post { id = 1, userId = 1, title = "updated", body = "updated body" })
        .Send())
      {
        Console.WriteLine($"Updated: {response.StatusCode}");
      }

      // PATCH - частичное изменение ресурса.
      using (var response = AppliedHttpClient.AppliedHttpClient.Patch($"{baseUrl}/posts/1")
        .BodyJson("{\"title\": \"patched\"}")
        .Send())
      {
        Console.WriteLine($"Patched: {response.StatusCode}");
      }

      // form-urlencoded данные.
      using (var response = AppliedHttpClient.AppliedHttpClient.Post($"{baseUrl}/posts")
        .BodyForm(new Dictionary<string, string> { { "title", "form title" }, { "body", "form body" } })
        .Send())
      {
        Console.WriteLine($"Form posted: {response.StatusCode}");
      }

      // HEAD запрос - только заголовки.
      using (var response = AppliedHttpClient.AppliedHttpClient.Head($"{baseUrl}/posts/1")
        .Send())
      {
        Console.WriteLine($"HEAD status: {response.StatusCode}, last-modified header: {response.GetHeader("Content-Length")}");
      }

      // DELETE - удаление ресурса.
      using (var response = AppliedHttpClient.AppliedHttpClient.Delete($"{baseUrl}/posts/1")
        .Send())
      {
        Console.WriteLine($"Deleted: {response.StatusCode}");
      }

      // Примеры аутентификации (раскомментируйте при необходимости):
      // Basic:  ...Get(url).Basic("login", "password").Send()
      // Bearer: ...Get(url).Bearer(token).Send()
      // NTLM:   ...Get(url).Ntlm("login", "password", "domain").Send()
      // Windows:...Get(url).DefaultCredentials().Send()

      // Загрузка файла (multipart/form-data):
      // using (var response = AppliedHttpClient.AppliedHttpClient.Post(uploadUrl)
      //   .Upload(@"C:\Temp\TestDoc.docx", "file")
      //   .Send())
      // {
      //   Console.WriteLine(await response.ReadAsStringAsync());
      // }

      // Обработка ошибок: код и тело ответа сервера доступны через AppliedException.
      try
      {
        using (AppliedHttpClient.AppliedHttpClient.Get($"{baseUrl}/posts/9999999").Send())
        {
          Console.WriteLine("Unexpected success.");
        }
      }
      catch (AppliedHttpClient.Infastructure.AppliedException ex)
      {
        // StatusCode и ErrorBody сохраняются в самом исключении,
        // поэтому доступны даже после освобождения ответа.
        Console.WriteLine($"Request failed. Status: {(int?)ex.StatusCode ?? 0}, error body: {ex.ErrorBody}");
      }

      // Ответ с кодом ошибки можно получить и без исключения:
      using (var response = AppliedHttpClient.AppliedHttpClient.Get($"{baseUrl}/posts/9999999")
        .WithoutThrowOnNonSuccessStatusCode()
        .Send())
      {
        Console.WriteLine($"No-throw mode status: {response.StatusCode}, IsSuccess: {response.IsSuccessStatusCode}");
      }
    }
  }
}
