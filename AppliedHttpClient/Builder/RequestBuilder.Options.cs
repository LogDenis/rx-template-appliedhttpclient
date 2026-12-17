using System;
using AppliedHttpClient.Infastructure;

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
    /// </summary>
    /// <param name="retries">Количество повторных попыток.</param>
    /// <param name="retryDelay">Интервал между попытками (по умолчанию 1 секунда).</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder WithRetries(int retries, TimeSpan? retryDelay = null)
    {
      if (retries < 0)
      {
        throw new ArgumentOutOfRangeException(nameof(retries), "Количество повторных попыток не может быть отрицательным.");
      }

      this.retries = retries;

      if (retryDelay.HasValue)
      {
        this.retryDelay = retryDelay.Value;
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
  }
}
