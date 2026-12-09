using Common.Http;

namespace Common.Services.Tests
{
    /// <summary>
    /// Minimal concrete subclass used only to exercise <see cref="ServiceBase"/>'s protected static
    /// members (<see cref="ServiceBase"/> itself cannot be instantiated directly).
    /// </summary>
    public class TestServiceBase(HttpClient httpClient, ITokenProvider tokenProvider)
        : ServiceBase(httpClient, tokenProvider)
    {
        public static Task<string?> ReadErrorMessage(HttpResponseMessage response, CancellationToken cancellationToken) =>
            ReadErrorMessageAsync(response, cancellationToken);
    }
}
