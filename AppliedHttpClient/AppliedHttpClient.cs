using AppliedHttpClient.Builder;
using Enums = AppliedHttpClient.Enums;
using HttpMethod = System.Net.Http.HttpMethod;
using System;
using System.Collections.Generic;

namespace AppliedHttpClient
{
  /// <summary>
  /// Определяет базовые методы запроса.
  /// </summary>
  public static class AppliedHttpClient
  {
    /// <summary>
    /// Отправить Get запрос.
    /// </summary>
    /// <param name="url">Адрес ресурса.</param>
    /// <returns>Конструктор запроса.</returns>
    public static RequestBuilder Get(string url)
    {
      return new RequestBuilder(url, HttpMethod.Get);
    }

    /// <summary>
    /// Отправить Post запрос.
    /// </summary>
    /// <param name="url">Адрес ресурса.</param>
    /// <returns>Конструктор запроса.</returns>
    public static RequestBuilder Post(string url)
    {
      return new RequestBuilder(url, HttpMethod.Post);
    }

    /// <summary>
    /// Отправить Put запрос.
    /// </summary>
    /// <param name="url">Адрес ресурса.</param>
    /// <returns>Конструктор запроса.</returns>
    public static RequestBuilder Put(string url)
    {
      return new RequestBuilder(url, HttpMethod.Put);
    }

    /// <summary>
    /// Отправить Patch запрос.
    /// </summary>
    /// <param name="url">Адрес ресурса.</param>
    /// <returns>Конструктор запроса.</returns>
    public static RequestBuilder Patch(string url)
    {
      return new RequestBuilder(url, new HttpMethod("PATCH"));
    }

    /// <summary>
    /// Отправить Delete запрос.
    /// </summary>
    /// <param name="url">Адрес ресурса.</param>
    /// <returns>Конструктор запроса.</returns>
    public static RequestBuilder Delete(string url)
    {
      return new RequestBuilder(url, HttpMethod.Delete);
    }

    /// <summary>
    /// Отправить Head запрос.
    /// </summary>
    /// <param name="url">Адрес ресурса.</param>
    /// <returns>Конструктор запроса.</returns>
    public static RequestBuilder Head(string url)
    {
      return new RequestBuilder(url, HttpMethod.Head);
    }

    /// <summary>
    /// Отправить Options запрос.
    /// </summary>
    /// <param name="url">Адрес ресурса.</param>
    /// <returns>Конструктор запроса.</returns>
    public static RequestBuilder Options(string url)
    {
      return new RequestBuilder(url, HttpMethod.Options);
    }

    /// <summary>
    /// Отправить запрос с произвольным HTTP методом.
    /// </summary>
    /// <param name="method">HTTP метод.</param>
    /// <param name="url">Адрес ресурса.</param>
    /// <returns>Конструктор запроса.</returns>
    public static RequestBuilder Send(string method, string url)
    {
      return new RequestBuilder(url, new HttpMethod(method));
    }

    /// <summary>
    /// Создать конструктор запроса с указанным HTTP методом и адресом ресурса.
    /// </summary>
    /// <param name="method">HTTP метод.</param>
    /// <param name="url">Адрес ресурса.</param>
    /// <returns>Конструктор запроса.</returns>
    public static RequestBuilder Request(Enums.HttpMethod method, string url)
    {
      return new RequestBuilder(url, method);
    }

    /// <summary>
    /// Сконструировать адрес ресурса относительно базового адреса
    /// (удобно для работы с одним API по нескольким эндпоинтам).
    /// </summary>
    /// <param name="baseUrl">Базовый адрес (например, <c>https://api.example.com/v1</c>).</param>
    /// <param name="relativePath">Относительный путь (например, <c>/posts/1</c>).</param>
    /// <returns>Полный адрес ресурса.</returns>
    public static string Url(string baseUrl, string relativePath)
    {
      if (string.IsNullOrWhiteSpace(baseUrl))
      {
        throw new ArgumentException("Базовый адрес не может быть пустым.", nameof(baseUrl));
      }

      if (string.IsNullOrEmpty(relativePath))
      {
        return baseUrl;
      }

      return baseUrl.TrimEnd('/') + "/" + relativePath.TrimStart('/');
    }
  }
}
