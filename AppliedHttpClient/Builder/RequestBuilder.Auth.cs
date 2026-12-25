using AppliedHttpClient.Enums;
using System;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace AppliedHttpClient.Builder
{
  /// <summary>
  /// Конструктор аутентификации.
  /// </summary>
  public partial class RequestBuilder
  {
    /// <summary>
    /// Добавить к запросу Basic аутентификацию.
    /// </summary>
    /// <param name="username">Логин.</param>
    /// <param name="password">Пароль.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Basic(string username, string password)
    {
      string token = Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Format("{0}:{1}", username, password)));

      return Header("Authorization", string.Format("{0} {1}", AuthenticationScheme.Basic, token));
    }

    /// <summary>
    /// Добавить к запросу Bearer аутентификацию.
    /// </summary>
    /// <param name="token">Токен.</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Bearer(string token)
    {
      return Header("Authorization", string.Format("{0} {1}", AuthenticationScheme.Bearer, token));
    }

    /// <summary>
    /// Добавить к запросу NTLM аутентификацию (аутентификация средствами сети).
    /// </summary>
    /// <param name="username">Логин.</param>
    /// <param name="password">Пароль.</param>
    /// <param name="domain">Домен (необязательно).</param>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder Ntlm(string username, string password, string domain = "")
    {
      networkCredential = new NetworkCredential(username, password, domain);

      return this;
    }

    /// <summary>
    /// Добавить к запросу аутентификацию учетными данными текущего пользователя Windows.
    /// </summary>
    /// <returns>Конструктор запроса.</returns>
    public RequestBuilder DefaultCredentials()
    {
      useDefaultCredentials = true;

      return this;
    }
  }
}
