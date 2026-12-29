using AppliedHttpClient.Enums;
using AppliedHttpClient.Infastructure;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;

namespace AppliedHttpClient.Builder
{
  /// <summary>
  /// Конструктор тела запроса. Тело задаётся фабрикой: содержимое создаётся заново
  /// на каждую попытку отправки и корректно переживает повторные попытки (retry).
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
      return SetContent(() => new StringContent(content, defaultEncoding, ContentType.ApplicationJson));
    }

    /// <summary>
    /// Отправить объект в виде JSON данных (сериализация через <see cref="JsonProvider"/>).
    /// Объект сериализуется один раз при построении запроса.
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
      return SetContent(() => new StringContent(content, defaultEncoding, ContentType.ApplicationXML));
    }

    /// <summary>
    /// Отправить текстовые данные (text/plain).
    /// </summary>
    /// <param name="content">Текстовые данные.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder BodyText(string content)
    {
      return SetContent(() => new StringContent(content, defaultEncoding, "text/plain"));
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

      // Материализуем один раз: перечисление может быть одноразовым (итератором).
      var fieldArray = fields.ToArray();

      return SetContent(() => new FormUrlEncodedContent(fieldArray));
    }

    /// <summary>
    /// Отправить form-urlencoded данные.
    /// </summary>
    /// <param name="fields">Поля формы.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder BodyForm(IDictionary<string, string> fields)
    {
      if (fields == null)
      {
        throw new ArgumentNullException(nameof(fields));
      }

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

      return SetContent(() =>
      {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(ContentType.ApplicationOctetStream);

        return content;
      });
    }

    /// <summary>
    /// Отправить произвольный поток (application/octet-stream).
    /// Перематываемый поток (CanSeek) при повторных попытках перематывается на исходную позицию;
    /// неперематываемый при включённых повторах однократно буферизуется в память.
    /// Поток принадлежит вызывающей стороне: библиотека его не освобождает.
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

      long initialPosition = stream.CanSeek ? stream.Position : 0L;
      byte[] buffered = null;

      return SetContent(() =>
      {
        Stream streamToSend;

        if (stream.CanSeek)
        {
          stream.Position = initialPosition;

          // StreamContent.Dispose() освобождает поток: прячем его за неосвобождающей обёрткой.
          streamToSend = new NonDisposingStream(stream);
        }
        else if (retries > 0)
        {
          // Неперематываемый поток можно прочитать только один раз:
          // при включённых повторах буферизуем его один раз при первой отправке.
          if (buffered == null)
          {
            using (var memory = new MemoryStream())
            {
              stream.CopyTo(memory);
              buffered = memory.ToArray();
            }
          }

          streamToSend = new MemoryStream(buffered);
        }
        else
        {
          streamToSend = new NonDisposingStream(stream);
        }

        var content = new StreamContent(streamToSend);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);

        return content;
      });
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
    /// Файл открывается заново на каждую попытку отправки и не загружается целиком в память.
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

      return SetContent(() =>
      {
        var multipart = new MultipartFormDataContent();

        try
        {
          multipart.Add(CreateFileContent(pathToFile, inputFormName, fileName));

          return multipart;
        }
        catch
        {
          multipart.Dispose();
          throw;
        }
      });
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

      var fileArray = files.ToArray();

      foreach (var file in fileArray)
      {
        if (!File.Exists(file.Value))
        {
          throw new FileNotFoundException("Файл не найден.", file.Value);
        }
      }

      return SetContent(() =>
      {
        var multipart = new MultipartFormDataContent();

        try
        {
          foreach (var file in fileArray)
          {
            multipart.Add(CreateFileContent(file.Value, file.Key, Path.GetFileName(file.Value)));
          }

          return multipart;
        }
        catch
        {
          // Освобождаем уже открытые файловые потоки при сбое построения содержимого.
          multipart.Dispose();
          throw;
        }
      });
    }

    /// <summary>
    /// Создать часть multipart с файлом. Поток файла освобождается вместе с содержимым.
    /// </summary>
    /// <param name="pathToFile">Путь до файла.</param>
    /// <param name="inputFormName">Имя контрола формы.</param>
    /// <param name="fileName">Имя файла, передаваемое серверу.</param>
    /// <returns>Содержимое формы с файлом.</returns>
    private static HttpContent CreateFileContent(string pathToFile, string inputFormName, string fileName)
    {
      var fileContent = new StreamContent(File.OpenRead(pathToFile));
      fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(ContentType.ApplicationOctetStream);
      fileContent.Headers.ContentDisposition = new System.Net.Http.Headers.ContentDispositionHeaderValue("form-data")
      {
        Name = "\"" + inputFormName + "\"",
        FileName = "\"" + fileName + "\""
      };

      return fileContent;
    }

    /// <summary>
    /// Установить фабрику содержимого запроса.
    /// </summary>
    /// <param name="factory">Фабрика содержимого: вызывается на каждую попытку отправки.</param>
    /// <returns>Конструктор запроса.</returns>
    private RequestBuilder SetContent(Func<HttpContent> factory)
    {
      if (Method == System.Net.Http.HttpMethod.Get || Method == System.Net.Http.HttpMethod.Head)
      {
        throw new InvalidOperationException("Невозможно использовать тело запроса при использовании Get или Head запроса.");
      }

      contentFactory = factory ?? throw new ArgumentNullException(nameof(factory));

      return this;
    }
  }
}