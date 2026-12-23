using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AdultDVDEmpire.Helpers.Utils;
using Xunit;

namespace AdultDVDEmpire.Tests
{
    public class HttpRequestDiagnosticsTests
    {
        [Fact]
        public async Task SendAsyncReturnsStatusAndElapsedTime()
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
            var expectedResponse = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

            var outcome = await HttpRequestDiagnostics.SendAsync(
                request,
                (_, _) => Task.FromResult(expectedResponse),
                CancellationToken.None);

            Assert.Same(expectedResponse, outcome.Response);
            Assert.True(outcome.DurationMilliseconds >= 0);
            Assert.Equal("HTTP 503", outcome.Failure);
        }

        [Fact]
        public async Task SendAsyncCategorizesTransportFailure()
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

            var outcome = await HttpRequestDiagnostics.SendAsync(
                request,
                (_, _) => throw new HttpRequestException("connection failed"),
                CancellationToken.None);

            Assert.Equal("transport error", outcome.Failure);
            Assert.IsType<HttpRequestException>(outcome.Exception);
            Assert.Null(outcome.Response);
        }

        [Fact]
        public async Task SendAsyncCategorizesTimeout()
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

            var outcome = await HttpRequestDiagnostics.SendAsync(
                request,
                (_, _) => throw new TaskCanceledException("request timed out"),
                CancellationToken.None);

            Assert.Equal("timeout", outcome.Failure);
        }

        [Fact]
        public async Task SendAsyncPropagatesCallerCancellation()
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
            using var cancellationSource = new CancellationTokenSource();
            cancellationSource.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                HttpRequestDiagnostics.SendAsync(
                    request,
                    (_, token) => throw new OperationCanceledException(token),
                    cancellationSource.Token));
        }

        [Fact]
        public void SafeRequestUriOmitsCredentialsAndQueryString()
        {
            var uri = new System.Uri("https://user:password@example.test/search?q=private&token=secret");

            var safeUri = HttpRequestDiagnostics.GetSafeRequestUri(uri);

            Assert.Equal("https://example.test/search", safeUri);
        }
    }
}
