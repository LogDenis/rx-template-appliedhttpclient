# AppliedHttpClient

Библиотека для работы с HTTP-запросами к REST API и SOAP сервисам. Построена на `HttpClient`
с поддержкой async/await, retry-политики, типизированного JSON и сборки единой DLL через ILRepack.

## Установка

### Вариант 1: Сборка единой DLL (рекомендуется для Directum RX)

```
dotnet build AppliedHttpClient\AppliedHttpClient.csproj -c Release
```

Готовый файл: `bin\Release\netstandard2.0\AppliedHttpClient.dll`. Newtonsoft.Json вшивается
внутрь (типы скрываются через `/internalize`, чтобы не конфликтовать с Newtonsoft.Json платформы).

> **Важно:** сшивка ILRepack выполняется только при сборке **на Windows** (см. условия таргета
> в csproj). При сборке на Linux/macOS получится DLL с внешней зависимостью Newtonsoft.Json 13.0.3 —
> её придётся поставлять вместе с библиотекой. Для кроссплатформенной сшивки можно заменить
> пакет `ILRepack` на `ILRepack.Lib.MSBuild.Task`.

### Вариант 2: NuGet пакет

```
dotnet pack AppliedHttpClient/AppliedHttpClient.csproj -c Release
```

## Быстрый старт

```csharp
using AppliedHttpClient;

// GET запрос с типизированным ответом
var user = await Http.Get("https://api.example.com/users/1").SendAsync<User>();

// POST с JSON телом
using (var response = await Http.Post("https://api.example.com/users")
    .BodyJson(new { Name = "Ivan", Age = 30 })
    .Basic("admin", "password")
    .SendAsync())
{
    Console.WriteLine($"Status: {response.StatusCode}");
    Console.WriteLine($"Body: {response.ReadAsString()}");
}
```

> **Directum RX:** имя класса `AppliedHttpClient` совпадает с корневым namespace, поэтому
> из прикладного кода вызывайте короткий фасад `Http` (как в примерах) либо добавьте алиас:
> `using Http = AppliedHttpClient.AppliedHttpClient;`.

## Основные возможности

### HTTP методы

```csharp
Http.Get(url); Http.Post(url); Http.Put(url); Http.Patch(url);
Http.Delete(url); Http.Head(url); Http.Options(url);
Http.Send("REPORT", url);                       // произвольный метод
Http.Request(AppliedHttpClient.Enums.HttpMethod.Put, url);
Http.Url("https://api.example.com/v1", "/posts/1"); // склейка базового адреса и пути
```

### Асинхронность

```csharp
using (var response = Http.Get(url).Send()) { }            // синхронно (для серверного кода RX)
using (var response = await Http.Get(url).SendAsync()) { } // асинхронно
var user = await Http.Get(url).SendAsync<User>(cancellationToken); // с токеном отмены
```

> Синхронный `Send()` не вызывайте из UI-потока настольного клиента — используйте `SendAsync()`.

### Типизированный JSON

```csharp
var user = await Http.Get(url).SendAsync<User>();   // отправить и сразу десериализовать
var user2 = Http.Get(url).Send<User>();             // синхронный вариант

using (var response = await Http.Get(url).SendAsync())
{
    var user3 = response.Json<User>();              // или разбор готового ответа
}
```

Сериализация настраивается через `JsonProvider.SerializeFunc` / `JsonProvider.DeserializeFunc`
(по умолчанию Newtonsoft.Json, `NullValueHandling.Ignore`).

### Аутентификация

```csharp
request.Bearer("eyJhbGciOiJIUzI1NiIs...");
request.Basic("username", "password");
request.Ntlm("user", "pass", "domain");   // NTLM/Kerberos сетевые учётные данные
request.DefaultCredentials();             // учётные данные текущего пользователя Windows
```

### Тело запроса

```csharp
request.BodyJson(new { Id = 1, Name = "Test" });   // объект (сериализация один раз при построении)
request.BodyJson("{\"Id\":1}");                    // готовая JSON строка
request.BodyXml("<root><item>value</item></root>");
request.BodyText("plain text content");
request.BodyBytes(fileBytes);
request.BodyStream(stream);                        // см. примечание ниже
request.BodyForm(new Dictionary<string, string> { ["key"] = "value" });
request.Upload(@"C:\path\to\file.pdf", "file");    // multipart: сначала путь, потом имя поля
request.Upload(@"C:\path\to\file.pdf", "file", "report.pdf");
request.Upload(new Dictionary<string, string> { ["avatar"] = avatarPath, ["doc"] = docPath });
```

Тело пересоздаётся на каждую retry-попытку: файлы открываются заново, перематываемый поток
перематывается на исходную позицию, неперематываемый при включённых повторах однократно
буферизуется в память. `BodyStream` не освобождает переданный поток — им владеет вызывающая сторона.

### Параметры и заголовки

```csharp
Http.Get("https://api.example.com/search")
    .Query("q", "httpClient")
    .Query("page", "2")
    .Header("Accept", "application/json")
    .Headers(new Dictionary<string, string> { ["X-Custom"] = "value" })
    .Send();
```

### Настройки запроса

```csharp
Http.Get(url)
    .Timeout(TimeSpan.FromMinutes(5))     // таймаут на каждую попытку; может быть больше глобального
    .WithRetries(3, TimeSpan.FromMilliseconds(100)) // экспоненциальный backoff: 100, 200, 400 мс...
    .WithoutThrowOnNonSuccessStatusCode() // не бросать исключение при 4xx/5xx
    .WithoutAutoRedirect()                // отключить переадресации 3xx
    .AllowInsecureCertificates()          // только dev/доверенные внутренние сервисы, см. ниже
    .Proxy("http://proxy:8080")
    .Cookies(cookieContainer)             // сессия между запросами
    .Send();
```

Retry выполняется для транспортных ошибок и кодов из `AppliedDefaults.RetryStatusCodes`
(по умолчанию 408, 429, 500, 502, 503, 504). Таймаут отсчитывается на каждую попытку отдельно.

> **AllowInsecureCertificates:** на .NET Core / .NET 5+ отключает проверку сертификата только
> для клиента библиотеки. На .NET Framework опция недоступна (бросается
> `PlatformNotSupportedException`): глобальное отключение проверки сертификатов затронуло бы
> весь процесс RX. Добавьте сертификат сервиса в доверенные корневые на машине
> (в Docker-контейнере Linux: положить CA в `/usr/local/share/ca-certificates` и выполнить
> `update-ca-certificates`).

### Глобальные настройки

```csharp
AppliedDefaults.Timeout = TimeSpan.FromSeconds(60);   // таймаут по умолчанию (3 минуты)
AppliedDefaults.Retries = 3;                          // повторы по умолчанию (0)
AppliedDefaults.RetryBaseDelay = TimeSpan.FromSeconds(1);
AppliedDefaults.UserAgent = "MyApp/2.0";
AppliedDefaults.DefaultHeaders["X-Api-Version"] = "2";
AppliedDefaults.Logger = (method, url, status, elapsed, error) =>
    Logger.DebugFormat("{0} {1}: {2} за {3} мс", method, url, status, elapsed.TotalMilliseconds);
```

Значения `AppliedDefaults` читаются в момент построения/отправки каждого запроса.
Не выводите в лог URL с секретами в query-параметрах.

## Обработка ошибок

```csharp
try
{
    var result = await Http.Post(url).BodyJson(data).SendAsync<Response>();
}
catch (AppliedException ex)
{
    Console.WriteLine($"HTTP Error: {(int?)ex.StatusCode}");
    Console.WriteLine($"Error Body: {ex.ErrorBody}");   // тело ответа с ошибкой
    Console.WriteLine($"Response: {ex.Response?.ReadAsString()}");
}
```

`StatusCode` и `ErrorBody` считываются сразу при создании исключения и доступны всегда.
При транспортном сбое (таймаут, недоступный хост) `Response`/`StatusCode` равны `null`,
причина — в `InnerException`. Явная отмена токеном пробрасывается как `OperationCanceledException`.

## Работа с ответом

```csharp
using (var response = await Http.Get(url).SendAsync())
{
    HttpStatusCode status = response.StatusCode;
    bool ok = response.IsSuccessStatusCode;
    string contentType = response.ContentType;
    string header = response.GetHeader("Content-Type");

    string body = response.ReadAsString();          // или await response.ReadAsStringAsync()
    byte[] bytes = response.BodyBytes;
    User obj = response.Json<User>();               // или await response.JsonAsync<User>()
    long length = response.ContentLength;
    response.SaveToFile(@"C:\downloads\file.bin");  // или await response.SaveAsFileAsync(path)
}
```

Тело ответа буферизуется в память при первом обращении; для очень больших ответов учитывайте расход памяти.

## Примеры использования

### Загрузка файла с retry

```csharp
using (var response = await Http.Get("https://example.com/large-file.zip")
    .Timeout(TimeSpan.FromMinutes(5))
    .WithRetries(3, TimeSpan.FromSeconds(1))
    .SendAsync())
{
    response.SaveToFile(@"C:\temp\file.zip");
}
```

### SOAP запрос

```csharp
var response = await Http.Post("https://service.svc/endpoint")
    .BodyXml(soapEnvelope)
    .Header("SOAPAction", "\"urn:GetData\"")
    .Header("Content-Type", "text/xml; charset=utf-8")
    .SendAsync();
```

### Загрузка нескольких файлов

```csharp
await Http.Post("https://api.example.com/upload")
    .Bearer(token)
    .Upload(new Dictionary<string, string>
    {
        ["avatar"] = @"C:\temp\avatar.png",
        ["document"] = @"C:\temp\doc.pdf"
    })
    .SendAsync();
```

## Архитектура

```
AppliedHttpClient/
├── AppliedHttpClient.cs            # Фасад (static methods)
├── Http.cs                         # Короткий фасад без коллизии с namespace
├── AppliedDefaults.cs              # Глобальные настройки
├── Builder/
│   ├── RequestBuilder.cs           # Отправка, retry, таймаут
│   ├── RequestBuilder.Body.cs      # Тело запроса (фабрики контента)
│   ├── RequestBuilder.Auth.cs      # Аутентификация
│   ├── RequestBuilder.Headers.cs   # Заголовки и query
│   └── RequestBuilder.Options.cs   # Опции выполнения
├── Enums/                          # HttpMethod, ContentType, AuthenticationScheme
└── Infastructure/
    ├── AppliedResponse.cs          # Ответ
    ├── AppliedException.cs         # Исключение
    ├── HttpClientFactory.cs        # Кэш HttpClient
    ├── JsonProvider.cs             # Абстракция JSON сериализации
    └── NonDisposingStream.cs       # Обёртка потока для retry
```

## Совместимость

- **Directum RX**: 4.0 и выше (netstandard2.0, .NET Framework 4.6.1+ / современные .NET)
- **.NET Core / .NET 5+**: полная поддержка async/await

## Тесты

Интеграционные тесты используют локальный HTTP сервер (HttpListener):

```
dotnet test AppliedHttpClient.Tests
```

Покрытие: базовые операции, авторизация, типы тела, retry (включая запросы с телом),
таймауты, multipart, все HTTP методы.

## Лицензия

MIT — см. файл [LICENSE](LICENSE).