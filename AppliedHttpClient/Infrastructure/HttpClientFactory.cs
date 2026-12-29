using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;

namespace AppliedHttpClient.Infastructure
{
  /// <summary>
  /// Конфигурация HTTP клиента. Используется как ключ кэша в <see cref="HttpClientFactory"/>.
  /// Пароль в ключ не входит: экземпляры различаются только по логину и режиму учетных данных.
  /// </summary>
  public class ClientConfiguration
  {
    /// <summary>
    /// Использовать учетные данные текущего пользователя Windows (NTLM/Windows auth).
    /// </summary>
    public bool UseDefaultCredentials { get; set; }

    /// <summary>
    /// Логин сетевых учетных данных (NTLM и т.п.) либо <c>null</c>.
    /// </summary>
    public string CredentialUserName { get; set; }

    /// <summary>
    /// Сетевые учетные данные (NTLM и т.п.) либо <c>null</c>.
    /// </summary>
    public NetworkCredential NetworkCredential { get; set; }

    /// <summary>
    /// Выполнять автоматические переадресации (3xx).
    /// </summary>
    public bool AllowAutoRedirect { get; set; } = true;

    /// <summary>
    /// Принимать SSL сертификаты, не прошедшие проверку.
    /// </summary>
    public bool AllowInsecureCertificates { get; set; }

    /// <summary>
    /// Прокси-сервер либо <c>null</c>.
    /// </summary>
    public IWebProxy Proxy { get; set; }

    /// <summary>
    /// Хранилище cookies либо <c>null</c>.
    /// </summary>
    public CookieContainer CookieContainer { get; set; }

    /// <summary>
    /// Ключ кэша клиента. Включает идентификатор экземпляра контейнера cookies,
    /// чтобы разные контейнеры не переиспользовали один клиент.
    /// </summary>
    public string CacheKey
    {
      get
      {
        return string.Format("{0}|{1}|{2}|{3}|{4}|{5}",
          UseDefaultCredentials,
          CredentialUserName,
          AllowAutoRedirect,
          AllowInsecureCertificates,
          Proxy != null ? Proxy.GetProxy(new Uri("https://appliedhttpclient.local")).AbsoluteUri : string.Empty,
          CookieContainer != null
            ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(CookieContainer).ToString()
            : string.Empty);
      }
    }
  }

  /// <summary>
  /// Фабрика HTTP клиентов. Кэширует экземпляры <see cref="HttpClient"/>
  /// по конфигурации, чтобы избежать исчерпания сокетов (socket exhaustion).
  /// </summary>
  public static class HttpClientFactory
  {
    /// <summary>
    /// Таймаут по умолчанию для всех запросов (переопределяется на уровне запроса
    /// через <c>RequestBuilder.Timeout</c>).
    /// </summary>
    public static TimeSpan DefaultTimeout = AppliedDefaults.Timeout;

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
    /// <param name="configuration">Конфигурация клиента.</param>
    /// <returns>Экземпляр HTTP клиента.</returns>
    public static HttpClient GetClient(ClientConfiguration configuration)
    {
      if (configuration == null)
      {
        throw new ArgumentNullException(nameof(configuration));
      }

      lock (syncRoot)
      {
        if (clients.TryGetValue(configuration.CacheKey, out HttpClient client))
        {
          return client;
        }

        var handler = new HttpClientHandler
        {
          UseDefaultCredentials = configuration.UseDefaultCredentials,
          AllowAutoRedirect = configuration.AllowAutoRedirect
        };

        if (configuration.NetworkCredential != null)
        {
          handler.Credentials = configuration.NetworkCredential;
        }

        if (configuration.Proxy != null)
        {
          handler.Proxy = configuration.Proxy;
          handler.UseProxy = true;
        }

        if (configuration.CookieContainer != null)
        {
          handler.CookieContainer = configuration.CookieContainer;
          handler.UseCookies = true;
        }

        if (configuration.AllowInsecureCertificates)
        {
          try
          {
            // .NET Core / .NET 5+: колбэк действует только на этот handler и не влияет
            // на другие HTTP-клиенты процесса. Выбор делается в рантайме: сборка под
            // netstandard2.0 исполняется и на .NET Framework, и на современных .NET.
            // Лямбда, а не DangerousAcceptAnyServerCertificateValidator:
            // этого хелпера нет в API surface netstandard2.0 (CS0117).
            handler.ServerCertificateCustomValidationCallback =
            (message, certificate, chain, sslPolicyErrors) => true;
          }
          catch (PlatformNotSupportedException)
          {
            // .NET Framework не поддерживает per-handler колбэк. Глобальный
            // ServicePointManager-колбэк намеренно НЕ включаем: он отключил бы проверку
            // сертификатов для всего процесса (всех интеграций решения Directum RX).
            throw new PlatformNotSupportedException(
            "AllowInsecureCertificates не поддерживается на .NET Framework: глобальное отключение " +
            "проверки сертификатов небезопасно. Добавьте сертификат сервиса в доверенные корневые " +
            "центры сертификации на машине.");
          }
        }

        client = new HttpClient(handler)
        {
          // Таймаут задаётся на каждую попытку через CancellationTokenSource в RequestBuilder:
          // фиксированный HttpClient.Timeout не позволил бы увеличить таймаут отдельного запроса.
          Timeout = System.Threading.Timeout.InfiniteTimeSpan
        };

        clients.Add(configuration.CacheKey, client);

        return client;
      }
    }

    /// <summary>
    /// Освободить все кэшированные HTTP клиенты.
    /// </summary>
    public static void ClearCache()
    {
      lock (syncRoot)
      {
        foreach (var client in clients.Values)
        {
          client.Dispose();
        }

        clients.Clear();
      }
    }
  }
}
