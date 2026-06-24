using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace TestRunner.Core.Execution;

internal sealed class ApiHttpClient
{
    private readonly HttpClient _client;

    public ApiHttpClient(HttpMessageHandler? handler = null)
    {
        _client = handler is null
            ? SharedClient
            : new HttpClient(handler);
    }

    private static readonly HttpClient SharedClient = new(new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.All
    });

    public async Task<string> ExecuteAsync(
        CurlCommandRequest request,
        string testDirectory,
        CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(
            string.IsNullOrEmpty(request.PostBody) ? HttpMethod.Get : HttpMethod.Post,
            request.Url);

        message.Headers.ExpectContinue = false;

        if (!string.IsNullOrEmpty(request.PostBody))
        {
            message.Content = new StringContent(request.PostBody, Encoding.UTF8, "application/json");
        }

        if (!string.IsNullOrWhiteSpace(request.SessionFileToReadFrom))
        {
            var sessionPath = Path.GetFullPath(Path.Combine(testDirectory, request.SessionFileToReadFrom));
            if (File.Exists(sessionPath))
            {
                var sessionId = (await File.ReadAllTextAsync(sessionPath, cancellationToken)).Trim();
                message.Headers.Add("Cookie", $"PHPSESSID={sessionId};");
            }
        }

        using var response = await _client.SendAsync(message, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(request.SessionFileToWriteTo))
        {
            var setCookie = response.Headers.TryGetValues("Set-Cookie", out var cookies)
                ? cookies.FirstOrDefault()
                : null;

            var sessionId = ExtractPhpSessionId(setCookie);
            if (!string.IsNullOrEmpty(sessionId))
            {
                var sessionPath = Path.GetFullPath(Path.Combine(testDirectory, request.SessionFileToWriteTo));
                Directory.CreateDirectory(Path.GetDirectoryName(sessionPath)!);
                await File.WriteAllTextAsync(sessionPath, sessionId, cancellationToken);
            }
        }

        if (response.StatusCode == HttpStatusCode.OK)
        {
            return TextEtalonComparer.NormalizeLineEndings(body);
        }

        return FormatHttpError(response.StatusCode);
    }

    private static string? ExtractPhpSessionId(string? setCookieHeader)
    {
        if (string.IsNullOrWhiteSpace(setCookieHeader))
        {
            return null;
        }

        const string prefix = "PHPSESSID=";
        var start = setCookieHeader.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return null;
        }

        start += prefix.Length;
        var end = setCookieHeader.IndexOf(';', start);
        return end < 0 ? setCookieHeader[start..] : setCookieHeader[start..end];
    }

    private static string FormatHttpError(HttpStatusCode statusCode)
    {
        var code = (int)statusCode;
        var suffix = statusCode switch
        {
            HttpStatusCode.BadRequest => " Bad Request",
            HttpStatusCode.Unauthorized => " Unauthorized",
            HttpStatusCode.NotFound => " Not Found",
            _ => string.Empty
        };

        return $"HTTP CODE={code}{suffix}";
    }
}
