// SPDX-License-Identifier: MIT

using System.Net;
using System.Text;
using System.Text.Json;

namespace OpenAccountLauncher.Tests;

internal sealed class TempFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "oal-tests-" + Guid.NewGuid().ToString("N"));

    public TempFolder() => Directory.CreateDirectory(Path);

    public void Dispose()
    {
        try { Directory.Delete(Path, true); } catch (IOException) { }
    }
}

internal sealed record SeenRequest(HttpMethod Method, string Address, string? Authorization, string Body);

internal sealed class StubServer : HttpMessageHandler
{
    private readonly Queue<(HttpStatusCode Status, string Body)> _answers = new();

    public List<SeenRequest> Seen { get; } = [];

    public StubServer Answer(HttpStatusCode status, string body)
    {
        _answers.Enqueue((status, body));
        return this;
    }

    public SessionClient Client() => new(new HttpClient(this));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        Seen.Add(new(request.Method, request.RequestUri!.AbsoluteUri, request.Headers.Authorization?.ToString(), body));
        var (status, answer) = _answers.Dequeue();
        return new HttpResponseMessage(status) { Content = new StringContent(answer, Encoding.UTF8, "application/json") };
    }
}

internal static class Fixtures
{
    public const string SessionValue = "SENTINEL-session-value-7f3a91c2";

    public static string IdentityToken(object claims) =>
        "e30." + SignInFlow.Base64Url(JsonSerializer.SerializeToUtf8Bytes(claims)) + ".c2ln";

    public static Account Account(string key, params (string Id, string Name)[] characters) =>
        new(key, SessionValue, characters.Select(c => new GameCharacter(c.Id, c.Name)).ToList(), new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));
}
