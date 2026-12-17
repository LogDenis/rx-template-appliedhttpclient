using System;
using System.Net;
using System.Net.Http;

namespace AppliedHttpClient.Infastructure
{
  /// <summary>
  /// Исключение, возникающее при выполнении HTTP запроса.
  /// Содержит ответ сервера (включая тело ошибки), если сервер ответил не успешно.
  /// </summary>
  public class AppliedException : Exception
  {
    /// <summary>
    /// Ответ сервера. Равен <c>null</c>, если запрос не был выполнен
    /// (например, таймаут или недоступен хост).
    /// </summary>
    public AppliedResponse Response { get; }

    /// <summary>
    /// Статус код ответа сервера, либо <c>0</c>, если ответа не было.
    /// </summary>
    public HttpStatusCode? StatusCode => Response?.StatusCode;

    /// <summary>
    /// Тело ответа с описанием ошибки в виде строки, либо пустая строка.
    /// </summary>
    public string ErrorBody => Response?.ReadAsStringAsync().GetAwaiter().GetResult() ?? string.Empty;

    /// <summary>
    /// Внутреннее исключение транспортного уровня (если было).
    /// </summary>
    public HttpRequestException HttpRequestException { get; }

    /// <summary>
    /// Исключение прикладного HTTP клиента.
    /// </summary>
    /// <param name="message">Сообщение об ошибке.</param>
    /// <param name="response">Ответ сервера (может быть <c>null</c>).</param>
    /// <param name="innerException">Внутреннее исключение.</param>
    public AppliedException(string message, AppliedResponse response = null, Exception innerException = null)
      : base(message, innerException)
    {
      Response = response;

      HttpRequestException = innerException as HttpRequestException;
    }
  }
}
