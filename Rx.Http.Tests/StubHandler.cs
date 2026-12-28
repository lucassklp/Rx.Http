using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Rx.Http.Tests
{
    // Replies with a canned response, without using the network.
    internal class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpResponseMessage> respond;

        public StubHandler(Func<HttpResponseMessage> respond)
        {
            this.respond = respond;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(respond());
        }
    }
}
