using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace GlassDock.Windows.Applications;

public sealed record MacIconResult(string AppName, string Creator, Uri Image);

public sealed class MacIconCatalog : IDisposable
{
    private const int ImageLimit = 1024 * 1024;
    private static readonly Uri SearchEndpoint = new("https://api.macosicons.com/api/v1/search");
    private readonly HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = TimeSpan.FromSeconds(12) };

    public async Task<IReadOnlyList<MacIconResult>> SearchAsync(string query, string key, CancellationToken cancellationToken)
    {
        query = query.Trim();
        key = key.Trim();
        if (query.Length is < 1 or > 100 || key.Length is < 1 or > 512 || key.Any(c => c is < '!' or > '~'))
            throw new InvalidDataException("Enter an app name and a valid macOSicons API key.");

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(12));
        using var request = new HttpRequestMessage(HttpMethod.Post, SearchEndpoint) { Content = JsonContent.Create(new { query }) };
        request.Headers.Add("x-api-key", key);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new InvalidDataException("macOSicons did not accept that API key.");
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new InvalidDataException("macOSicons rate limit reached. Try again later.");
        response.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await ReadLimitedAsync(response, 128 * 1024, limit.Token));
        if (body.RootElement.ValueKind != JsonValueKind.Object ||
            !body.RootElement.TryGetProperty("hits", out var hits) || hits.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("macOSicons returned an unexpected search response.");

        var results = new List<MacIconResult>();
        foreach (var hit in hits.EnumerateArray())
        {
            var app = Field(hit, "appName");
            if (app.Length == 0 || !Uri.TryCreate(Field(hit, "lowResPngUrl", 2048), UriKind.Absolute, out var image) || !IsIconImage(image))
                continue;
            var credit = Field(hit, "credit");
            var uploadedBy = Field(hit, "uploadedBy");
            if (uploadedBy.Length == 0 && hit.TryGetProperty("uploadedBy", out var uploader))
                uploadedBy = Field(uploader, "username");
            if (uploadedBy.Length != 0 && !credit.Equals(uploadedBy, StringComparison.OrdinalIgnoreCase))
                credit = credit.Length == 0 ? uploadedBy : $"{credit} · {uploadedBy}";
            results.Add(new(app, credit, image));
            if (results.Count == 10) break;
        }
        return results;
    }

    public async Task<byte[]> DownloadAsync(Uri image, CancellationToken cancellationToken)
    {
        if (!IsIconImage(image)) throw new InvalidDataException("Unrecognized macOSicons image URL.");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(12));
        using var response = await http.GetAsync(image, HttpCompletionOption.ResponseHeadersRead, limit.Token);
        response.EnsureSuccessStatusCode();
        var bytes = await ReadLimitedAsync(response, ImageLimit, limit.Token);
        if (!bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
            throw new InvalidDataException("macOSicons returned a file that is not PNG.");
        return bytes;
    }

    private static bool IsIconImage(Uri url) => url.IsAbsoluteUri && url.Scheme == Uri.UriSchemeHttps &&
        url.IsDefaultPort && url.UserInfo.Length == 0 && url.Host == "s3-new.macosicons.com" &&
        url.AbsolutePath.StartsWith("/macosicons/parse/", StringComparison.Ordinal) &&
        url.AbsolutePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

    private static string Field(JsonElement element, string name, int max = 160)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var field) ||
            field.ValueKind != JsonValueKind.String) return "";
        var text = field.GetString()!.Trim();
        return text.Length > max ? text[..max] : text;
    }

    private static async Task<byte[]> ReadLimitedAsync(HttpResponseMessage response, int size, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength > size) throw new InvalidDataException("macOSicons response is too large.");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int count;
        while ((count = await stream.ReadAsync(chunk, cancellationToken)) != 0)
        {
            if (buffer.Length + count > size) throw new InvalidDataException("macOSicons response is too large.");
            buffer.Write(chunk, 0, count);
        }
        return buffer.ToArray();
    }

    public void Dispose() => http.Dispose();
}
