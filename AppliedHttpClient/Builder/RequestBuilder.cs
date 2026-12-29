using Enums = AppliedHttpClient.Enums;
using AppliedHttpClient.Infastructure;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AppliedHttpClient.Builder
{
  /// <summary>
  /// Конструктор запроса. Изолированный экземпляр: все методы возвращают <c>this</c>,
  /// что позволяет строить запрос цепочкой. Потокобезопасен при условии,
  /// что один экземпляр не изменяется из нескольких потоков одновременно.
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
    /// Фабрика содержимого тела запроса. Вызывается на КАЖДУЮ попытку отправки:
    /// HttpRequestMessage.Dispose() освобождает и Content, поэтому переиспользовать
    /// один экземпляр HttpContent между повторными попытками нельзя.
    /// </summary>
    private Func<HttpContent> contentFactory;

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
    private int retries = AppliedDefaults.Retries;

    /// <summary>
    /// Базовый интервал между повторными попытками (растет экспоненциально).
    /// </summary>
    private TimeSpan retryBaseDelay = AppliedDefaults.RetryBaseDelay;

    /// <summary>
    /// Считать ли коды ошибок HTTP (4xx, 5xx) неудачей: выбрасывать <see cref="AppliedException"/>
    /// и выполнять повторные попытки для кодов из <see cref="AppliedDefaults.RetryStatusCodes"/>.
    /// </summary>
    private bool throwOnNonSuccessStatusCode = true;

    /// <summary>
    /// Разрешить автоматические переадресации (3xx).
    /// </summary>
    private bool allowAutoRedirect = AppliedDefaults.AllowAutoRedirect;

    /// <summary>
    /// Принимать SSL сертификаты, не прошедшие проверку.
    /// </summary>
    private bool allowInsecureCertificates = AppliedDefaults.AllowInsecureCertificates;

    /// <summary>
    /// Прокси-сервер либо <c>null</c>.
    /// </summary>
    private IWebProxy proxy = AppliedDefaults.Proxy;

    /// <summary>
    /// Хранилище cookies либо <c>null</c>.
    /// </summary>
    private CookieContainer cookieContainer = AppliedDefaults.CookieContainer;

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

      // Глобальные заголовки по умолчанию: конкретный запрос может их переопределить.
      foreach (var header in AppliedDefaults.DefaultHeaders)
      {
        headers[header.Key] = header.Value;
      }

      if (!string.IsNullOrWhiteSpace(AppliedDefaults.UserAgent))
      {
        headers["User-Agent"] = AppliedDefaults.UserAgent;
      }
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
      try
      {
        return SendAsync(CancellationToken.None).GetAwaiter().GetResult();
      }
      catch (AggregateException ex) when (ex.InnerException != null)
      {
        // Синхронная обертка не должна "светить" AggregateException:
        // разворачиваем в исходное исключение (AppliedException / OperationCanceledException и т.п.).
        var flattened = ex.Flatten();
        throw flattened.InnerExceptions.Count == 1 ? flattened.InnerException : flattened;
      }
    }

    /// <summary>
    /// Выполнить запрос синхронно и десериализовать JSON ответ в объект типа <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">Целевой тип.</typeparam>
    /// <returns>Десериализованный объект.</returns>
    public T Send<T>()
    {
      using (var response = Send())
      {
        return response.Json<T>();
      }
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

      HttpClient client = HttpClientFactory.GetClient(BuildClientConfiguration());
      // Таймаут применяется к каждой попытке через связанный CTS. Значение по умолчанию
      // читается в момент отправки: client.Timeout = InfiniteTimeSpan (см. HttpClientFactory),
      // поэтому таймаут запроса может быть как меньше, так и больше глобального значения.
      TimeSpan effectiveTimeout = timeout ?? AppliedDefaults.Timeout;

      Exception lastException = null;
      var stopwatch = Stopwatch.StartNew();

      for (int attempt = 0; attempt <= retries; attempt++)
      {
        if (attempt > 0)
        {
          // Экспоненциальный backoff: base * 2^(attempt-1), но не более RetryMaxDelay.
          double delayMs = Math.Min(
            retryBaseDelay.TotalMilliseconds * Math.Pow(2, attempt - 1),
            AppliedDefaults.RetryMaxDelay.TotalMilliseconds);

          await Task.Delay(TimeSpan.FromMilliseconds(delayMs), cancellationToken).ConfigureAwait(false);
        }

        using (var requestMessage = BuildRequestMessage())
        {
          var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

          if (effectiveTimeout != System.Threading.Timeout.InfiniteTimeSpan)
          {
            linkedCts.CancelAfter(effectiveTimeout);
          }

          try
          {
            HttpResponseMessage response = await client.SendAsync(requestMessage, linkedCts.Token).ConfigureAwait(false);

            if (throwOnNonSuccessStatusCode && !response.IsSuccessStatusCode)
            {
              var errorResponse = new AppliedResponse(response);

              // Повтор выполняется только для кодов из списка retry и только пока попытки не исчерпаны.
              bool shouldRetry = AppliedDefaults.RetryStatusCodes.Contains(response.StatusCode)
                && attempt < retries;

              if (!shouldRetry)
              {
                stopwatch.Stop();
                Log(stopwatch.Elapsed, (int)response.StatusCode, null);

                // AppliedException считывает StatusCode и ErrorBody сразу в конструкторе,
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

            stopwatch.Stop();
            Log(stopwatch.Elapsed, (int)response.StatusCode, null);

            return new AppliedResponse(response);
          }
          catch (AppliedException)
          {
            // Готовое исключение с сохраненными данными ответа пробрасываем наверх как есть.
            throw;
          }
          catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
          {
            // Явная отмена вызывающей стороной не является ошибкой транспорта:
            // пробрасываем отмену как есть, без обертывания в AppliedException.
            stopwatch.Stop();
            Log(stopwatch.Elapsed, -1, "Отменено токеном отмены.");
            throw;
          }
          catch (OperationCanceledException ex)
          {
            // Таймаут попытки (внешний токен не отменён): считаем ошибкой выполнения,
            // повторные попытки допускаются. Тип исключения сохраняем для диагностики.
            lastException = ex;
          }
          catch (Exception ex)
          {
            lastException = ex;
          }
          finally
          {
            linkedCts.Dispose();
          }
        }
      }

      stopwatch.Stop();
      Log(stopwatch.Elapsed, -1, lastException?.Message);

      string failureReason = lastException is OperationCanceledException
        ? string.Format("истёк таймаут ({0} с)", effectiveTimeout.TotalSeconds)
        : lastException?.Message;

      throw new AppliedException(
        string.Format("Запрос {0} {1} выполнен с ошибкой после {2} попыток: {3}",
          Method.Method, BuildUrl(), retries + 1, failureReason),
        response: null,
        innerException: lastException);
    }

    /// <summary>
    /// Выполнить запрос асинхронно и десериализовать JSON ответ в объект типа <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">Целевой тип.</typeparam>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Задача, результатом которой является десериализованный объект.</returns>
    public async Task<T> SendAsync<T>(CancellationToken cancellationToken = default(CancellationToken))
    {
      using (var response = await SendAsync(cancellationToken).ConfigureAwait(false))
      {
        return await response.JsonAsync<T>().ConfigureAwait(false);
      }
    }

    /// <summary>
    /// Сформировать конфигурацию HTTP клиента для запроса.
    /// </summary>
    private ClientConfiguration BuildClientConfiguration()
    {
      return new ClientConfiguration
      {
        UseDefaultCredentials = useDefaultCredentials,
        CredentialUserName = networkCredential?.UserName,
        NetworkCredential = networkCredential,
        AllowAutoRedirect = allowAutoRedirect,
        AllowInsecureCertificates = allowInsecureCertificates,
        Proxy = proxy,
        CookieContainer = cookieContainer
      };
    }

    /// <summary>
    /// Записать результат запроса в лог (если логирование включено).
    /// </summary>
    private void Log(TimeSpan elapsed, int statusCode, string errorMessage)
    {
      Action<string, string, int, TimeSpan, string> logger = AppliedDefaults.Logger;

      logger?.Invoke(Method.Method, BuildUrl(), statusCode, elapsed, errorMessage);
    }

    /// <summary>
    /// Сформировать сообщение запроса.
    /// </summary>
    private HttpRequestMessage BuildRequestMessage()
    {
      var requestMessage = new HttpRequestMessage(Method, BuildUrl());

      // Новое содержимое на каждую попытку: предыдущее освобождено вместе с HttpRequestMessage.
      HttpContent content = contentFactory?.Invoke();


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
        string.Format(CultureInfo.InvariantCulture, "{0}={1}", Uri.EscapeDataString(p.Key), Uri.EscapeDataString(p.Value ?? string.Empty))));

      return Url.Contains("?") ? Url + "&" + query : Url + "?" + query;
    }
  }
}
