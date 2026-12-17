using AppliedHttpClient.Enums;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;

namespace AppliedHttpClient.Infastructure
{
  /// <summary>
  /// Фабрика HTTP клиентов. Кэширует экземпляры <see cref="HttpClient"/>
  /// по конфигурации, чтобы избежать исчерпания сокетов (socket exhaustion).
  /// </summary>
  public static class HttpClientFactory
  {
    /// <summary>
    /// Таймаут по умолчанию для всех запросов.
    /// </summary>
    public static TimeSpan DefaultTimeout = TimeSpan.FromMinutes(3);

    /// <summary>
    /// Хранилище кэшированных клиентов.
    /// </summary>
    private static readonly Dictionary<string, HttpClient> clients = new Dictionary<string, HttpClient>();

    /// <summary>
    /// Блокировка доступа к хранилищу.
    /// </summary>
    private static readonly object syncRoot = new object();

    /// <summary>
    /// Получить HTTP клиент для указанной конфигурации.
    /// </summary>
    /// <param name="useDefaultCredentials">Использовать учетные данные по умолчанию.</param>
    /// <param name="networkCredential">Сетевые учетные данные (NTLM и т.п.) либо <c>null</c>.</param>
    /// <param name="allowAutoRedirect">Выполнять автоматические переадресации.</param>
    /// <returns>Экземпляр HTTP клиента.</returns>
    public static HttpClient GetClient(bool useDefaultCredentials, NetworkCredential networkCredential, bool allowAutoRedirect)
    {
      string key = string.Format("{0}|{1}|{2}|{3}",
        useDefaultCredentials,
        networkCredential?.UserName,
        networkCredential?.Password,
        allowAutoRedirect);

      lock (syncRoot)
      {
        if (clients.TryGetValue(key, out HttpClient client))
        {
          return client;
        }

        var handler = new HttpClientHandler
        {
          UseDefaultCredentials = useDefaultCredentials,
          AllowAutoRedirect = allowAutoRedirect
        };

        if (networkCredential != null)
        {
          handler.Credentials = networkCredential;
        }

        client = new HttpClient(handler)
        {
          Timeout = DefaultTimeout
        };

        clients.Add(key, client);

        return client;
      }
    }
  }
}
