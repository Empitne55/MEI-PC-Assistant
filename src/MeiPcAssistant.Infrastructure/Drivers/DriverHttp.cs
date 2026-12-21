using System.Net;
using System.Net.Http;

namespace MeiPcAssistant.Infrastructure.Drivers;

/// <summary>HTTP-клиенты модуля драйверов. Закрытые/неофициальные хосты не используются.</summary>
internal static class DriverHttp
{
    public static HttpClient Shared { get; } = CreateShared();

    public static HttpRequestMessage CreateRequest(string url)
        => new(HttpMethod.Get, url)
        {
            Headers =
            {
                { "User-Agent", "MEI-PC-Assistant/1.0" },
                { "Accept-Language", "en-US,en;q=0.9" }
            }
        };

    public static HttpClient CreateDownloadClient() => new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.All,
        ConnectTimeout = TimeSpan.FromSeconds(15)
    })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    private static HttpClient CreateShared()
    {
        var client = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(15)
        })
        {
            Timeout = TimeSpan.FromSeconds(45)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MEI-PC-Assistant/1.0");
        return client;
    }
}
