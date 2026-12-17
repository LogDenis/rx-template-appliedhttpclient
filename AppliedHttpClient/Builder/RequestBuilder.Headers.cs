using System;
using System.Collections.Generic;

namespace AppliedHttpClient.Builder
{
  /// <summary>
  /// Конструктор заголовков запроса.
  /// </summary>
  public partial class RequestBuilder
  {
    /// <summary>
    /// Добавить заголовок к запросу. Существующий заголовок с таким именем заменяется.
    /// </summary>
    /// <param name="key">Имя заголовка.</param>
    /// <param name="value">Значение заголовка.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Header(string key, string value)
    {
      if (string.IsNullOrWhiteSpace(key))
      {
        throw new ArgumentException("Имя заголовка не может быть пустым.", nameof(key));
      }

      headers[key] = value;

      return this;
    }

    /// <summary>
    /// Добавить заголовки к запросу. Существующие заголовки с такими именами заменяются.
    /// </summary>
    /// <param name="newHeaders">Словарь заголовков.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Headers(IDictionary<string, string> newHeaders)
    {
      if (newHeaders == null)
      {
        throw new ArgumentNullException(nameof(newHeaders));
      }

      foreach (var header in newHeaders)
      {
        Header(header.Key, header.Value);
      }

      return this;
    }

    /// <summary>
    /// Добавить параметр строки запроса (query string).
    /// </summary>
    /// <param name="key">Имя параметра.</param>
    /// <param name="value">Значение параметра.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Query(string key, string value)
    {
      queryParameters.Add(new KeyValuePair<string, string>(key, value));

      return this;
    }

    /// <summary>
    /// Добавить параметры строки запроса (query string).
    /// </summary>
    /// <param name="parameters">Параметры.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Query(IDictionary<string, string> parameters)
    {
      if (parameters == null)
      {
        throw new ArgumentNullException(nameof(parameters));
      }

      foreach (var parameter in parameters)
      {
        Query(parameter.Key, parameter.Value);
      }

      return this;
    }
  }
}
