using AppliedHttpClient.Infastructure;
using System;
using System.Net;

namespace AppliedHttpClient.Builder
{
  /// <summary>
  /// Конструктор параметров выполнения запроса.
  /// </summary>
  public partial class RequestBuilder
  {
    /// <summary>
    /// Задать таймаут запроса.
    /// </summary>
    /// <param name="timeout">Интервал таймаута.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Timeout(TimeSpan timeout)
    {
      if (timeout <= TimeSpan.Zero && timeout != System.Threading.Timeout.InfiniteTimeSpan)
      {
        throw new ArgumentOutOfRangeException(nameof(timeout),
          "Таймаут должен быть положительным либо System.Threading.Timeout.InfiniteTimeSpan.");
      }

      this.timeout = timeout;

      return this;
    }

    /// <summary>
    /// Задать таймаут запроса в секундах.
    /// </summary>
    /// <param name="seconds">Количество секунд.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Timeout(int seconds)
    {
      return Timeout(TimeSpan.FromSeconds(seconds));
    }

    /// <summary>
    /// Задать количество повторных попыток при ошибке выполнения запроса.
    /// Повтор выполняется для транспортных ошибок и HTTP кодов из
    /// <see cref="AppliedDefaults.RetryStatusCodes"/> с экспоненциальной задержкой.
    /// </summary>
    /// <param name="retries">Количество повторных попыток.</param>
    /// <param name="retryBaseDelay">Базовый интервал между попытками (по умолчанию 1 секунда,
    /// далее удваивается: 1s, 2s, 4s, ... но не более <see cref="AppliedDefaults.RetryMaxDelay"/>).</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder WithRetries(int retries, TimeSpan? retryBaseDelay = null)
    {
      if (retries < 0)
      {
        throw new ArgumentOutOfRangeException(nameof(retries), "Количество повторных попыток не может быть отрицательным.");
      }

      this.retries = retries;

      if (retryBaseDelay.HasValue)
      {
        this.retryBaseDelay = retryBaseDelay.Value;
      }

      return this;
    }

    /// <summary>
    /// Не считать HTTP коды ошибок (4xx, 5xx) неудачей: ответ с любым кодом будет возвращен
    /// без выброса исключения (по умолчанию коды ошибок приводят к <see cref="AppliedException"/>).
    /// </summary>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder WithoutThrowOnNonSuccessStatusCode()
    {
      throwOnNonSuccessStatusCode = false;

      return this;
    }

    /// <summary>
    /// Отключить автоматические HTTP переадресации (3xx) для этого запроса.
    /// </summary>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder WithoutAutoRedirect()
    {
      allowAutoRedirect = false;

      return this;
    }

    /// <summary>
    /// Принимать SSL сертификаты, не прошедшие проверку (самоподписанные и т.п.).
    /// Используйте только во время разработки или для доверенных внутренних сервисов.
    /// </summary>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder AllowInsecureCertificates()
    {
      allowInsecureCertificates = true;

      return this;
    }

    /// <summary>
    /// Выполнить запрос через прокси-сервер.
    /// </summary>
    /// <param name="proxy">Прокси-сервер.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Proxy(IWebProxy proxy)
    {
      if (proxy == null)
      {
        throw new ArgumentNullException(nameof(proxy));
      }

      this.proxy = proxy;

      return this;
    }

    /// <summary>
    /// Выполнить запрос через прокси-сервер по адресу.
    /// </summary>
    /// <param name="host">Адрес прокси (например, <c>http://proxy:8080</c>).</param>
    /// <param name="credentials">Учетные данные прокси (необязательно).</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Proxy(string host, NetworkCredential credentials = null)
    {
      var webProxy = new WebProxy(host);

      if (credentials != null)
      {
        webProxy.Credentials = credentials;
      }

      return Proxy(webProxy);
    }

    /// <summary>
    /// Использовать указанное хранилище cookies (сохраняет сессию между запросами).
    /// </summary>
    /// <param name="cookieContainer">Хранилище cookies.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Cookies(CookieContainer cookieContainer)
    {
      if (cookieContainer == null)
      {
        throw new ArgumentNullException(nameof(cookieContainer));
      }

      this.cookieContainer = cookieContainer;

      return this;
    }
  }
}
