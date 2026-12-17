using System;

namespace AppliedHttpClient.Infastructure
{
  /// <summary>
  /// Провайдер сериализации JSON. По умолчанию используется <see cref="Newtonsoft.Json"/>,
  /// подключенный к библиотеке как обязательная зависимость (netstandard2.0 совместим
  /// со .NET Framework 4.5+ и всеми версиями Directum RX).
  /// </summary>
  public static class JsonProvider
  {
    /// <summary>
    /// Настройки сериализации по умолчанию.
    /// </summary>
    public static Newtonsoft.Json.JsonSerializerSettings DefaultSettings = new Newtonsoft.Json.JsonSerializerSettings
    {
      NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore
    };

    /// <summary>
    /// Пользовательская функция сериализации объекта в JSON строку.
    /// Можно заменить, например, на System.Text.Json:
    /// <c>JsonProvider.SerializeFunc = o =&gt; System.Text.Json.JsonSerializer.Serialize(o);</c>
    /// </summary>
    public static Func<object, string> SerializeFunc =
      obj => Newtonsoft.Json.JsonConvert.SerializeObject(obj, DefaultSettings);

    /// <summary>
    /// Пользовательская функция десериализации JSON строки в объект типа <typeparamref name="T"/>.
    /// </summary>
    public static Func<string, Type, object> DeserializeFunc =
      (json, type) => Newtonsoft.Json.JsonConvert.DeserializeObject(json, type, DefaultSettings);

    /// <summary>
    /// Сериализовать объект в JSON строку.
    /// </summary>
    /// <param name="value">Объект сериализации.</param>
    /// <returns>JSON строка.</returns>
    public static string Serialize(object value)
    {
      return SerializeFunc(value);
    }

    /// <summary>
    /// Десериализовать JSON строку в объект указанного типа.
    /// </summary>
    /// <param name="json">JSON строка.</param>
    /// <param name="type">Целевой тип.</param>
    /// <returns>Десериализованный объект.</returns>
    public static object Deserialize(string json, Type type)
    {
      return DeserializeFunc(json, type);
    }

    /// <summary>
    /// Десериализовать JSON строку в объект типа <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">Целевой тип.</typeparam>
    /// <param name="json">JSON строка.</param>
    /// <returns>Десериализованный объект.</returns>
    public static T Deserialize<T>(string json)
    {
      return (T)DeserializeFunc(json, typeof(T));
    }
  }
}
