using Rx.Http.Exceptions;
using Rx.Http.Logging;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Rx.Http.Tests
{
    public class ResponseHandlingTests
    {
        private const string Url = "https://example.com/";

        private static RxHttpClient CreateClient(HttpStatusCode status, string body, RxHttpLogger logger = null)
        {
            return new RxHttpClient(new HttpClient(new StubHandler(() => new HttpResponseMessage(status)
            {
                Content = new StringContent(body)
            })), logger);
        }

        [Theory]
        [InlineData(HttpStatusCode.NoContent)]
        [InlineData(HttpStatusCode.OK)]
        public async Task TestEmptySuccessfulResponseReturnsDefault(HttpStatusCode status)
        {
            using var client = CreateClient(status, string.Empty);

            Assert.Null(await client.Delete<SerializerTestModel>(Url));
        }

        [Theory]
        [InlineData(HttpStatusCode.BadRequest, "{\"error\":\"invalid name\"}")]
        [InlineData(HttpStatusCode.OK, "this is not json")]
        public async Task TestResponseBodyIsReadableFromException(HttpStatusCode status, string body)
        {
            using var client = CreateClient(status, body);

            var exception = await Assert.ThrowsAsync<RxHttpRequestException>(
                async () => await client.Get<SerializerTestModel>(Url));

            using var response = exception.Response;
            Assert.Equal(status, response.StatusCode);
            Assert.Equal(body, await response.Content.ReadAsStringAsync());
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task TestLoggerFailureDoesNotFailRequest(bool synchronous)
        {
            var logger = new FailingLogger(synchronous);
            using var client = CreateClient(HttpStatusCode.OK, "{\"Id\":1}", logger);

            var model = await client.Get<SerializerTestModel>(Url);

            Assert.Equal(1, model.Id);
            Assert.Equal(2, logger.Calls);
        }

        private class FailingLogger : RxHttpLogger
        {
            private readonly bool synchronous;

            public int Calls { get; private set; }

            public FailingLogger(bool synchronous)
            {
                this.synchronous = synchronous;
            }

            public Task OnSend(HttpRequestMessage httpContent, Guid requestId) => Fail();

            public Task OnReceive(HttpResponseMessage httpResponse, string url, HttpMethod method, Guid requestId) => Fail();

            private Task Fail()
            {
                Calls++;
                var exception = new IOException("Log unavailable");
                return synchronous ? throw exception : Task.FromException(exception);
            }
        }
    }
}
