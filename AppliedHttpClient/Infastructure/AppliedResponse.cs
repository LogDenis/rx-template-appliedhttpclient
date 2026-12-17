using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace AppliedHttpClient.Infastructure
{
  /// <summary>
  /// Прикладной ответ.
  /// Тело ответа читается один раз и кэшируется в памяти,
  /// поэтому свойства и методы можно вызывать многократно.
  /// </summary>
  public class AppliedResponse : IDisposable
  {
    /// <summary>
    /// Кэш тела ответа.
    /// </summary>
    private byte[] body;

    /// <summary>
    /// Ответ HTTP клиента.
    /// </summary>
    private readonly HttpResponseMessage httpResponseMessage;

    /// <summary>
    /// Прикладной ответ.
    /// </summary>
    /// <param name="httpResponseMessage">Ответ HTTP клиента.</param>
    public AppliedResponse(HttpResponseMessage httpResponseMessage)
    {
      this.httpResponseMessage = httpResponseMessage;

      StatusCode = httpResponseMessage.StatusCode;
      IsSuccessStatusCode = httpResponseMessage.IsSuccessStatusCode;
      ReasonPhrase = httpResponseMessage.ReasonPhrase;
      Version = httpResponseMessage.Version;
      RequestMessage = httpResponseMessage.RequestMessage;
      Headers = BuildHeaders(httpResponseMessage);
      ContentType = httpResponseMessage.Content?.Headers?.ContentType?.ToString();
    }

    /// <summary>
    /// Статус код ответа.
    /// </summary>
    public HttpStatusCode StatusCode { get; }

    /// <summary>
    /// Признак успешного ответа (код 2xx).
    /// </summary>
    public bool IsSuccessStatusCode { get; }

    /// <summary>
    /// Текстовое описание статуса ответа.
    /// </summary>
    public string ReasonPhrase { get; }

    /// <summary>
    /// Версия HTTP протокола ответа.
    /// </summary>
    public Version Version { get; }

    /// <summary>
    /// Запрос, на который получен ответ.
    /// </summary>
    public HttpRequestMessage RequestMessage { get; }

    /// <summary>
    /// HTTP заголовки ответа.
    /// </summary>
    public IDictionary<string, string> Headers { get; }

    /// <summary>
    /// Значение заголовка Content-Type ответа.
    /// </summary>
    public string ContentType { get; }

    /// <summary>
    /// Получить значение заголовка ответа по имени.
    /// </summary>
    /// <param name="name">Имя заголовка.</param>
    /// <returns>Значение заголовка либо <c>null</c>, если заголовок отсутствует.</returns>
    public string GetHeader(string name)
    {
      return Headers.TryGetValue(name, out string value) ? value : null;
    }

    /// <summary>
    /// Поток, содержащий тело ответа.
    /// </summary>
    public Stream Response => new MemoryStream(BodyBytes, writable: false);

    /// <summary>
    /// Байты тела ответа (читаются и кэшируются при первом обращении).
    /// </summary>
    public byte[] BodyBytes
    {
      get
      {
        if (body == null)
        {
          body = httpResponseMessage.Content != null
            ? httpResponseMessage.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
            : Array.Empty<byte>();
        }

        return body;
      }
    }

    /// <summary>
    /// Длина тела ответа в байтах.
    /// </summary>
    public long ContentLength => BodyBytes.LongLength;

    /// <summary>
    /// Прочитать тело ответа как строку.
    /// </summary>
    /// <returns>Тело ответа в виде строки.</returns>
    public async Task<string> ReadAsStringAsync()
    {
      using (var stream = Response)
      using (var reader = new StreamReader(stream, Encoding.UTF8))
      {
        return await reader.ReadToEndAsync();
      }
    }

    /// <summary>
    /// Сохранить тело ответа в файл.
    /// </summary>
    /// <param name="path">Путь к файлу.</param>
    public async Task SaveAsFileAsync(string path)
    {
      using (var fileStream = File.Create(path))
      {
        await Response.CopyToAsync(fileStream);
      }
    }

    /// <summary>
    /// Освободить ресурсы ответа.
    /// </summary>
    public void Dispose()
    {
      httpResponseMessage?.Dispose();
    }

    /// <summary>
    /// Собрать заголовки ответа в словарь.
    /// </summary>
    private static IDictionary<string, string> BuildHeaders(HttpResponseMessage response)
    {
      var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

      foreach (var header in response.Headers)
      {
        headers[header.Key] = string.Join(", ", header.Value);
      }

      if (response.Content != null)
      {
        foreach (var header in response.Content.Headers)
        {
          headers[header.Key] = string.Join(", ", header.Value);
        }
      }

      return headers;
    }
  }
}
