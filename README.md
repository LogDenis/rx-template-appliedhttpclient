# AppliedHttpClient

Библиотека для работы с HTTP-запросами к REST API и SOAP сервисам. Переписана на `HttpClient` с поддержкой async/await, retry-политики, типизированного JSON и сборки единой DLL через ILRepack.

## Установка

### Вариант 1: Сборка единой DLL (рекомендуется для Directum RX)

```powershell
dotnet build AppliedHttpClient\AppliedHttpClient.csproj -c Release
```

Готовый файл будет в `bin\Release\netstandard2.0\AppliedHttpClient.dll` (~700 КБ). Зависимости уже внутри — просто скопируйте его в папку решений Directum RX.

### Вариант 2: NuGet пакет

```bash
dotnet pack AppliedHttpClient/AppliedHttpClient.csproj -c Release
```

## Быстрый старт

```csharp
using AppliedHttpClient;

// GET запрос с типизированным ответом
var user = await AppliedHttpClient.Get("https://api.example.com/users/1")
    .SendAsync<User>();

// POST с JSON телом
var response = await AppliedHttpClient.Post("https://api.example.com/users")
    .BodyJson(new { Name = "Ivan", Age = 30 })
    .AuthBasic("admin", "password")
    .SendAsync();

Console.WriteLine($"Status: {response.StatusCode}");
Console.WriteLine($"Body: {response.Body}");
```

## Основные возможности

### HTTP методы

Все стандартные методы доступны как статические методы фасада:

```csharp
AppliedHttpClient.Get(url);
AppliedHttpClient.Post(url);
AppliedHttpClient.Put(url);
AppliedHttpClient.Patch(url);
AppliedHttpClient.Delete(url);
AppliedHttpClient.Head(url);
AppliedHttpClient.Options(url);
AppliedHttpClient.Send(method, url); // произвольный метод
```

### Асинхронность

Каждый билдер поддерживает синхронный и асинхронный запуск:

```csharp
// Синхронно (для совместимости с Directum RX)
var response = AppliedHttpClient.Get(url).Send();

// Асинхронно
var response = await AppliedHttpClient.Get(url).SendAsync();

// С токеном отмены
var response = await AppliedHttpClient.Get(url).SendAsync(cancellationToken);
```

### Типизированный JSON

```csharp
public class User 
{
    public string Name { get; set; }
    public int Age { get; set; }
}

// Отправка и получение объекта напрямую
var user = await AppliedHttpClient.Get("https://api.example.com/users/1")
    .SendAsync<User>();

// Или разбор готового ответа
var response = await AppliedHttpClient.Get("https://api.example.com/users/1").SendAsync();
var user = response.Json<User>();
```

### Аутентификация

```csharp
// Bearer token
request.Bearer("eyJhbGciOiJIUzI1NiIs...");

// Basic auth
request.Basic("username", "password");

// API Key в заголовке
request.ApiKey("X-API-Key", "secret-key");

// Windows credentials (NTLM)
request.WindowsCredentials("domain", "user", "pass");
```

### Тело запроса

```csharp
// JSON объект (сериализация через Newtonsoft.Json)
request.BodyJson(new { Id = 1, Name = "Test" });

// XML
request.BodyXml("<root><item>value</item></root>");

// Текст / байты / поток
request.BodyText("plain text content");
request.BodyBytes(fileBytes);
request.BodyStream(stream);

// Form URL-encoded
request.BodyForm(new Dictionary<string, string> 
{ 
    ["key"] = "value",
    ["name"] = "Ivan" 
});

// Multipart upload
request.Upload("file", @"C:\path\to\file.pdf");
request.Upload("document", stream, "application/pdf", "report.pdf");
```

### Параметры и заголовки

```csharp
AppliedHttpClient.Get("https://api.example.com/search")
    .QueryParam("q", "httpClient")
    .QueryParam("page", 1)
    .Header("Accept", "application/json")
    .Headers(new Dictionary<string, string> { ["X-Custom"] = "value" })
    .Send();
```

### Настройки запроса

```csharp
AppliedHttpClient.Get(url)
    .Timeout(TimeSpan.FromSeconds(30))
    .Retry(maxAttempts: 3, initialDelayMs: 100)          // экспоненциальный backoff
    .WithoutThrowOnNonSuccessStatusCode()                // не бросать исключение при 4xx/5xx
    .AllowInsecureRedirects()                            // разрешить http->https редиректы
    .DisableSslValidation()                              // игнорировать ошибки сертификатов (только dev!)
    .UseProxy("http://proxy:8080")                       // прокси сервер
    .EnableCookies()                                     // хранить cookies между запросами
    .LogRequest(response => Console.WriteLine(response.Body))  // логирование
    .Send();
```

### Глобальные настройки

```csharp
// Применяются ко всем новым запросам по умолчанию
AppliedDefaults.DefaultTimeout = TimeSpan.FromSeconds(60);
AppliedDefaults.DefaultRetryCount = 3;
AppliedDefaults.DefaultUserAgent = "MyApp/2.0";
```

## Обработка ошибок

Библиотека выбрасывает `AppliedException` при HTTP ошибках (если не включён `WithoutThrowOnNonSuccessStatusCode`) или транспортных сбоях:

```csharp
try
{
    var result = await AppliedHttpClient.Post(url).BodyJson(data).SendAsync<Response>();
}
catch (AppliedException ex)
{
    Console.WriteLine($"HTTP Error: {ex.StatusCode}");
    Console.WriteLine($"Error Body: {ex.ErrorBody}");       // тело ответа с ошибкой
    Console.WriteLine($"Response: {ex.Response?.Body}");
}
catch (Exception ex)
{
    Console.WriteLine($"Network error: {ex.Message}");
}
```

## Работа с ответом

```csharp
var response = await AppliedHttpClient.Get(url).SendAsync();

// Статус и заголовки
int status = response.StatusCode;
bool ok = response.IsSuccessStatusCode;
string header = response.Headers["Content-Type"];

// Тело
string body = response.Body;
byte[] bytes = response.BodyBytes;
T obj = response.Json<T>();                    // десериализация JSON
response.SaveTo(@"C:\downloads\file.bin");     // сохранение в файл
```

## Примеры использования

### Загрузка файла с retry

```csharp
var data = await AppliedHttpClient.Get("https://example.com/large-file.zip")
    .Timeout(TimeSpan.FromMinutes(5))
    .Retry(3, 1000)
    .SendAsync();

data.SaveTo(@"C:\temp\file.zip");
```

### SOAP запрос

```csharp
var soapEnvelope = "<?xml version=\"1.0\"?><soap:Envelope>...</soap:Envelope>";

var response = await AppliedHttpClient.Post("https://service.svc/endpoint")
    .BodyXml(soapEnvelope)
    .Header("SOAPAction", "\"urn:GetData\"")
    .ContentType("text/xml; charset=utf-8")
    .SendAsync();
```

### Загрузка нескольких файлов

```csharp
await AppliedHttpClient.Post("https://api.example.com/upload")
    .Bearer(token)
    .Upload("avatar", avatarStream, "image/png", "avatar.png")
    .Upload("document", docStream, "application/pdf", "doc.pdf")
    .Field("description", "Profile update")
    .SendAsync();
```

## Архитектура

```
AppliedHttpClient/
├── AppliedHttpClient.cs      # Фасад (static methods)
├── RequestBuilder.cs         # Fluent builder
├── RequestBuilder.Body.cs    # Методы тела запроса
├── AppliedResponse.cs        # Ответ
├── AppliedException.cs       # Исключение
├── AppliedDefaults.cs        # Глобальные настройки
└── JsonProvider.cs           # Абстракция JSON сериализации
```

## Совместимость

- **Directum RX**: Все версии (netstandard2.0, работает с .NET Framework 4.6.1+)
- **.NET Core / .NET 5+**: Полная поддержка async/await
- **Unity / Xamarin**: Требуется проверка SSL настроек

## Тесты

Интеграционные тесты используют локальный HTTP сервер (HttpListener):

```bash
dotnet test AppliedHttpClient.Tests
```

Покрытие: базовые операции, авторизация, типы тела, retry, таймауты, multipart, все HTTP методы.

## Лицензия

### B. Копирование репозитория в систему контроля версий.
Рекомендуемый вариант для проектов внедрения.
1. В системе контроля версий с поддержкой git создать новый репозиторий.
2. Склонировать репозиторий rx-template-appliedhttpclient в папку с ключом --mirror.
3. Перейти в папку из п. 2.
4. Импортировать клонированный репозиторий в систему контроля версий командой:
git push –mirror <Адрес репозитория из п. 1>
