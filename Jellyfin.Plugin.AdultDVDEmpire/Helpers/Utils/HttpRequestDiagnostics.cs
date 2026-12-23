using System;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace AdultDVDEmpire.Helpers.Utils
{
    internal static class HttpRequestDiagnostics
    {
        public static string GetSafeRequestUri(Uri uri)
        {
            if (uri == null)
            {
                return "<invalid URL>";
            }

            return $"{uri.Scheme}://{uri.Authority}{uri.AbsolutePath}";
        }

        public static async Task<HttpRequestOutcome> SendAsync(
            HttpRequestMessage request,
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync,
            CancellationToken cancellationToken)
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                var response = await sendAsync(request, cancellationToken).ConfigureAwait(false);
                stopwatch.Stop();
                var failure = response.IsSuccessStatusCode ? null : $"HTTP {(int)response.StatusCode}";
                return new HttpRequestOutcome(response, stopwatch.ElapsedMilliseconds, failure, null);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException exception)
            {
                stopwatch.Stop();
                return new HttpRequestOutcome(null, stopwatch.ElapsedMilliseconds, "timeout", exception);
            }
            catch (Exception exception)
            {
                stopwatch.Stop();
                return new HttpRequestOutcome(null, stopwatch.ElapsedMilliseconds, "transport error", exception);
            }
        }

        internal sealed class HttpRequestOutcome
        {
            public HttpRequestOutcome(HttpResponseMessage response, long durationMilliseconds, string failure, Exception exception)
            {
                this.Response = response;
                this.DurationMilliseconds = durationMilliseconds;
                this.Failure = failure;
                this.Exception = exception;
            }

            public HttpResponseMessage Response { get; }

            public long DurationMilliseconds { get; }

            public string Failure { get; }

            public Exception Exception { get; }
        }
    }
}
