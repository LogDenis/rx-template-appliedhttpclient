using Enums = AppliedHttpClient.Enums;
using AppliedHttpClient.Infastructure;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AppliedHttpClient.Builder
{
  /// <summary>
  /// Конструктор запроса.
  /// </summary>
  public partial class RequestBuilder
  {
    /// <summary>
    /// Кодировка по умолчанию для текстовых данных.
    /// </summary>
    private static readonly Encoding defaultEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Заголовки запроса.
    /// </summary>
    private readonly Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Параметры строки запроса (query string).
    /// </summary>
    private readonly List<KeyValuePair<string, string>> queryParameters = new List<KeyValuePair<string, string>>();

    /// <summary>
    /// Содержимое тела запроса.
    /// </summary>
    private HttpContent content;

    /// <summary>
    /// Сетевые учетные данные (NTLM и т.п.).
    /// </summary>
    private NetworkCredential networkCredential;

    /// <summary>
    /// Использовать учетные данные текущего пользователя.
    /// </summary>
    private bool useDefaultCredentials;

    /// <summary>
    /// Таймаут запроса.
    /// </summary>
    private TimeSpan? timeout;

    /// <summary>
    /// Количество повторных попыток при ошибке выполнения запроса.
    /// </summary>
    private int retries;

    /// <summary>
    /// Считать ли коды ошибок HTTP (4xx, 5xx) неудачей для повторных попыток и выброса исключения.
    /// </summary>
    private bool throwOnNonSuccessStatusCode = true;

    /// <summary>
    /// Интервал между повторными попытками.
    /// </summary>
    private TimeSpan retryDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Адрес ресурса.
    /// </summary>
    public string Url { get; set; }

    /// <summary>
    /// Отправляемый HTTP метод.
    /// </summary>
    public System.Net.Http.HttpMethod Method { get; set; }

    /// <summary>
    /// Конструктор.
    /// </summary>
    /// <param name="url">Адрес ресурса.</param>
    /// <param name="method">Отправляемый HTTP метод.</param>
    public RequestBuilder(string url, System.Net.Http.HttpMethod method)
    {
      Url = url;
      Method = method;
    }

    /// <summary>
    /// Конструктор.
    /// </summary>
    /// <param name="url">Адрес ресурса.</param>
    /// <param name="method">Отправляемый HTTP метод.</param>
    public RequestBuilder(string url, Enums.HttpMethod method)
      : this(url, ToSystemHttpMethod(method))
    {
    }

    /// <summary>
    /// Преобразовать перечисление HTTP методов в системный объект.
    /// </summary>
    private static System.Net.Http.HttpMethod ToSystemHttpMethod(Enums.HttpMethod method)
    {
      switch (method)
      {
        case Enums.HttpMethod.Get: return System.Net.Http.HttpMethod.Get;
        case Enums.HttpMethod.Post: return System.Net.Http.HttpMethod.Post;
        case Enums.HttpMethod.Put: return System.Net.Http.HttpMethod.Put;
        case Enums.HttpMethod.Delete: return System.Net.Http.HttpMethod.Delete;
        case Enums.HttpMethod.Patch: return new System.Net.Http.HttpMethod("PATCH");
        case Enums.HttpMethod.Head: return System.Net.Http.HttpMethod.Head;
        case Enums.HttpMethod.Options: return System.Net.Http.HttpMethod.Options;
        default: throw new ArgumentOutOfRangeException(nameof(method));
      }
    }

    /// <summary>
    /// Выполнить запрос синхронно и вернуть ответ.
    /// </summary>
    /// <returns>Прикладной ответ.</returns>
    public AppliedResponse Send()
    {
      return SendAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Выполнить запрос асинхронно и вернуть ответ.
    /// </summary>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Задача, результатом которой является прикладной ответ.</returns>
    public async Task<AppliedResponse> SendAsync(CancellationToken cancellationToken = default(CancellationToken))
    {
      if (string.IsNullOrWhiteSpace(Url))
      {
        throw new InvalidOperationException("Не задан адрес ресурса.");
      }

      HttpClient client = HttpClientFactory.GetClient(useDefaultCredentials, networkCredential, allowAutoRedirect: true);

      Exception lastException = null;

      for (int attempt = 0; attempt <= retries; attempt++)
      {
        if (attempt > 0)
        {
          await Task.Delay(retryDelay, cancellationToken);
        }

        using (var requestMessage = BuildRequestMessage())
        {
          CancellationTokenSource linkedCts = timeout.HasValue
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : null;

          linkedCts?.CancelAfter(timeout.Value);

          try
          {
            HttpResponseMessage response = await client.SendAsync(requestMessage, linkedCts?.Token ?? cancellationToken);

            if (throwOnNonSuccessStatusCode && !response.IsSuccessStatusCode)
            {
              var errorResponse = new AppliedResponse(response);

              // Для кодов 4xx повтор запроса не выполняется.
              if ((int)response.StatusCode < 500 || attempt == retries)
              {
                // AppliedException считивает StatusCode и ErrorBody сразу в конструкторе,
                // поэтому данные сохранятся даже после освобождения ответа ниже.
                throw new AppliedException(
                  string.Format("Запрос {0} {1} завершился с кодом ошибки {2} ({3}).",
                    Method.Method, BuildUrl(), (int)response.StatusCode, response.ReasonPhrase),
                  errorResponse);
              }

              errorResponse.Dispose();
              lastException = null;
              continue;
            }

            return new AppliedResponse(response);
          }
          catch (AppliedException)
          {
            // Готовое исключение с сохраненными данными ответа пробрасываем наверх как есть.
            throw;
          }
          catch (Exception ex) when (!(ex is OperationCanceledException) || !cancellationToken.IsCancellationRequested)
          {
            lastException = ex;
          }
          finally
          {
            linkedCts?.Dispose();
          }
        }
      }

      throw new AppliedException(
        string.Format("Запрос {0} {1} выполнен с ошибкой после {2} попыток.", Method.Method, BuildUrl(), retries + 1),
        response: null,
        innerException: lastException);
    }

    /// <summary>
    /// Сформировать сообщение запроса.
    /// </summary>
    private HttpRequestMessage BuildRequestMessage()
    {
      var requestMessage = new HttpRequestMessage(Method, BuildUrl());

      // Заголовки содержимого (Content-Type и прочие) нельзя добавлять в коллекцию заголовков запроса:
      // они применяются к содержимому, перекрывая значение по умолчанию.
      var contentHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
      {
        "Content-Type", "Content-Transfer-Encoding", "Content-Encoding",
        "Content-ID", "Content-Base", "Content-Location"
      };

      foreach (var header in headers)
      {
        if (content != null && contentHeaders.Contains(header.Key))
        {
          content.Headers.Remove(header.Key);
          content.Headers.TryAddWithoutValidation(header.Key, header.Value);

          continue;
        }

        bool added = requestMessage.Headers.TryAddWithoutValidation(header.Key, header.Value);

        if (!added && content != null)
        {
          content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
      }

      if (content != null)
      {
        requestMessage.Content = content;
      }

      return requestMessage;
    }

    /// <summary>
    /// Сформировать адрес ресурса с учетом параметров строки запроса.
    /// </summary>
    private string BuildUrl()
    {
      if (queryParameters.Count == 0)
      {
        return Url;
      }

      string query = string.Join("&", queryParameters.Select(p =>
        string.Format("{0}={1}", Uri.EscapeDataString(p.Key), Uri.EscapeDataString(p.Value ?? string.Empty))));

      return Url.Contains("?") ? Url + "&" + query : Url + "?" + query;
    }
  }
}
