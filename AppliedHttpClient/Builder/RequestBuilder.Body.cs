using AppliedHttpClient.Enums;
using AppliedHttpClient.Infastructure;
using HttpMethod = System.Net.Http.HttpMethod;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;

namespace AppliedHttpClient.Builder
{
  /// <summary>
  /// Конструктор тела запроса.
  /// </summary>
  public partial class RequestBuilder
  {
    /// <summary>
    /// Отправить JSON данные.
    /// </summary>
    /// <param name="content">JSON данные.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder BodyJson(string content)
    {
      return SetContent(new StringContent(content, defaultEncoding, ContentType.ApplicationJson));
    }

    /// <summary>
    /// Отправить объект в виде JSON данных (сериализация через <see cref="JsonProvider"/>).
    /// </summary>
    /// <param name="value">Объект сериализации.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder BodyJson(object value)
    {
      if (value == null)
      {
        throw new ArgumentNullException(nameof(value));
      }

      return BodyJson(JsonProvider.Serialize(value));
    }

    /// <summary>
    /// Отправить XML данные.
    /// </summary>
    /// <param name="content">XML данные.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder BodyXml(string content)
    {
      return SetContent(new StringContent(content, defaultEncoding, ContentType.ApplicationXML));
    }

    /// <summary>
    /// Отправить текстовые данные (text/plain).
    /// </summary>
    /// <param name="content">Текстовые данные.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder BodyText(string content)
    {
      return SetContent(new StringContent(content, defaultEncoding, "text/plain"));
    }

    /// <summary>
    /// Отправить form-urlencoded данные.
    /// </summary>
    /// <param name="fields">Поля формы.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder BodyForm(IEnumerable<KeyValuePair<string, string>> fields)
    {
      if (fields == null)
      {
        throw new ArgumentNullException(nameof(fields));
      }

      return SetContent(new FormUrlEncodedContent(fields));
    }

    /// <summary>
    /// Отправить form-urlencoded данные.
    /// </summary>
    /// <param name="fields">Поля формы.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder BodyForm(IDictionary<string, string> fields)
    {
      return BodyForm(fields.Select(f => new KeyValuePair<string, string>(f.Key, f.Value)));
    }

    /// <summary>
    /// Отправить бинарные данные (application/octet-stream).
    /// </summary>
    /// <param name="bytes">Байты данных.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder BodyBytes(byte[] bytes)
    {
      if (bytes == null)
      {
        throw new ArgumentNullException(nameof(bytes));
      }

      var content = new ByteArrayContent(bytes);
      content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(ContentType.ApplicationOctetStream);

      return SetContent(content);
    }

    /// <summary>
    /// Отправить произвольный поток (application/octet-stream).
    /// Данные читаются из потока стримингом, без загрузки целиком в память.
    /// </summary>
    /// <param name="stream">Поток данных.</param>
    /// <param name="contentType">Content-Type (по умолчанию application/octet-stream).</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder BodyStream(Stream stream, string contentType = ContentType.ApplicationOctetStream)
    {
      if (stream == null)
      {
        throw new ArgumentNullException(nameof(stream));
      }

      var content = new StreamContent(stream);
      content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);

      return SetContent(content);
    }

    /// <summary>
    /// Загрузить файл (multipart/form-data).
    /// </summary>
    /// <param name="pathToFile">Путь до файла.</param>
    /// <param name="inputFormName">Имя контрола формы.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Upload(string pathToFile, string inputFormName)
    {
      return Upload(pathToFile, inputFormName, Path.GetFileName(pathToFile));
    }

    /// <summary>
    /// Загрузить файл (multipart/form-data) с указанным именем файла.
    /// </summary>
    /// <param name="pathToFile">Путь до файла.</param>
    /// <param name="inputFormName">Имя контрола формы.</param>
    /// <param name="fileName">Имя файла, передаваемое серверу.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Upload(string pathToFile, string inputFormName, string fileName)
    {
      if (!File.Exists(pathToFile))
      {
        throw new FileNotFoundException("Файл не найден.", pathToFile);
      }

      // Поток открывается и передается в содержимое: файл не загружается целиком в память.
      // Освобождается автоматически вместе с HttpContent после выполнения запроса.
      var fileStream = File.OpenRead(pathToFile);

      var multipart = new MultipartFormDataContent();

      var fileContent = new StreamContent(fileStream);
      fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(ContentType.ApplicationOctetStream);
      fileContent.Headers.ContentDisposition = new System.Net.Http.Headers.ContentDispositionHeaderValue("form-data")
      {
        Name = "\"" + inputFormName + "\"",
        FileName = "\"" + fileName + "\""
      };

      multipart.Add(fileContent);

      return SetContent(multipart);
    }

    /// <summary>
    /// Загрузить несколько файлов (multipart/form-data).
    /// </summary>
    /// <param name="files">Словарь: имя контрола формы - путь до файла.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Upload(IEnumerable<KeyValuePair<string, string>> files)
    {
      if (files == null)
      {
        throw new ArgumentNullException(nameof(files));
      }

      var multipart = new MultipartFormDataContent();

      foreach (var file in files)
      {
        if (!File.Exists(file.Value))
        {
          throw new FileNotFoundException("Файл не найден.", file.Value);
        }

        var fileContent = new StreamContent(File.OpenRead(file.Value));
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(ContentType.ApplicationOctetStream);
        fileContent.Headers.ContentDisposition = new System.Net.Http.Headers.ContentDispositionHeaderValue("form-data")
        {
          Name = "\"" + file.Key + "\"",
          FileName = "\"" + Path.GetFileName(file.Value) + "\""
        };

        multipart.Add(fileContent);
      }

      return SetContent(multipart);
    }

    /// <summary>
    /// Установить содержимое запроса.
    /// </summary>
    /// <param name="newContent">Содержимое запроса.</param>
    /// <returns>Конструктор запроса.</returns>
    private RequestBuilder SetContent(HttpContent newContent)
    {
      if (Method == HttpMethod.Get || Method == HttpMethod.Head)
      {
        throw new InvalidOperationException("Невозможно использовать тело запроса при использовании Get или Head запроса.");
      }

      content = newContent;

      return this;
    }
  }
}
