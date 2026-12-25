using System;
using System.Collections.Generic;
using System.Net;

namespace AppliedHttpClient
{
  /// <summary>
  /// Глобальные настройки по умолчанию для всех запросов библиотеки.
  /// Значения применяются к каждому новому <see cref="Builder.RequestBuilder"/>,
  /// пока не переопределены методами конструктора запроса.
  /// </summary>
  public static class AppliedDefaults
  {
    /// <summary>
    /// Таймаут запроса по умолчанию (3 минуты).
    /// </summary>
    public static TimeSpan Timeout = TimeSpan.FromMinutes(3);

    /// <summary>
    /// Количество повторных попыток при ошибке выполнения запроса по умолчанию (0 - без повторов).
    /// </summary>
    public static int Retries = 0;

    /// <summary>
    /// Базовый интервал между повторными попытками по умолчанию (экспоненциальный backoff).
    /// </summary>
    public static TimeSpan RetryBaseDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Максимальный интервал между повторными попытками.
    /// </summary>
    public static TimeSpan RetryMaxDelay = TimeSpan.FromSeconds(30);

    /// <summary>
    /// HTTP коды, при которых выполняется повторная попытка запроса
    /// (по умолчанию 408, 429, 500, 502, 503, 504).
    /// </summary>
    public static ISet<HttpStatusCode> RetryStatusCodes = new HashSet<HttpStatusCode>
    {
      HttpStatusCode.RequestTimeout,
      (HttpStatusCode)429, // Too Many Requests
      HttpStatusCode.InternalServerError,
      HttpStatusCode.BadGateway,
      HttpStatusCode.ServiceUnavailable,
      HttpStatusCode.GatewayTimeout
    };

    /// <summary>
    /// Выполнять автоматические HTTP переадресации (3xx).
    /// </summary>
    public static bool AllowAutoRedirect = true;

    /// <summary>
    /// Принимать SSL сертификаты, не прошедшие проверку (самоподписанные и т.п.).
    /// Используйте только во время разработки или для доверенных внутренних сервисов.
    /// </summary>
    public static bool AllowInsecureCertificates = false;

    /// <summary>
    /// Прокси-сервер по умолчанию либо <c>null</c> (без прокси).
    /// </summary>
    public static IWebProxy Proxy = null;

    /// <summary>
    /// Хранилище cookies по умолчанию. Если <c>null</c>, cookies не сохраняются между запросами.
    /// </summary>
    public static CookieContainer CookieContainer = null;

    /// <summary>
    /// Отправитель запроса (User-Agent) по умолчанию.
    /// </summary>
    public static string UserAgent = "AppliedHttpClient";

    /// <summary>
    /// Заголовки, добавляемые к каждому запросу по умолчанию (например, постоянные Authorization).
    /// Переопределяются заголовками конкретного запроса.
    /// </summary>
    public static readonly IDictionary<string, string> DefaultHeaders =
      new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Функция логирования каждого выполненного запроса:
    /// параметры - метод, url, статус код (или -1 при ошибке транспорта), длительность, сообщение ошибки.
    /// </summary>
    public static Action<string, string, int, TimeSpan, string> Logger = null;
  }
}
