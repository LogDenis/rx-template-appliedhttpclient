using AppliedHttpClient.Builder;
using Enums = AppliedHttpClient.Enums;
using HttpMethod = System.Net.Http.HttpMethod;

namespace AppliedHttpClient
{
    /// <summary>
    /// Короткий фасад библиотеки. Имя класса не совпадает с корневым namespace,
    /// поэтому из прикладного кода Directum RX достаточно using AppliedHttpClient;
    /// и вызова Http.Get(url). Прямой вызов AppliedHttpClient.Get(url) из внешнего
    /// namespace не компилируется (CS0234): имя упирается в namespace.
    /// Альтернатива без этого класса: using Http = AppliedHttpClient.AppliedHttpClient;
    /// </summary>
    public static class Http
    {
        public static RequestBuilder Get(string url) => new RequestBuilder(url, HttpMethod.Get);
        public static RequestBuilder Post(string url) => new RequestBuilder(url, HttpMethod.Post);
        public static RequestBuilder Put(string url) => new RequestBuilder(url, HttpMethod.Put);
        public static RequestBuilder Patch(string url) => new RequestBuilder(url, new HttpMethod("PATCH"));
        public static RequestBuilder Delete(string url) => new RequestBuilder(url, HttpMethod.Delete);
        public static RequestBuilder Head(string url) => new RequestBuilder(url, HttpMethod.Head);
        public static RequestBuilder Options(string url) => new RequestBuilder(url, HttpMethod.Options);
        public static RequestBuilder Send(string method, string url) => new RequestBuilder(url, new HttpMethod(method));
        public static RequestBuilder Request(Enums.HttpMethod method, string url) => new RequestBuilder(url, method);
        public static string Url(string baseUrl, string relativePath) => AppliedHttpClient.Url(baseUrl, relativePath);
    }
}