using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reactive.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Rx.Http.Extensions;
using Xunit;

namespace Rx.Http.Tests
{
    public class NavigatorTests
    {
        private static readonly Uri Url = new Uri("https://example.com/");
        private readonly RxNavigator navigator;

        public NavigatorTests()
        {
            navigator = new RxNavigator(new HttpClient(new CookieHandler()));
        }

        [Fact]
        public async Task TestCleanCookie()
        {
            await navigator.Get(Url.AbsoluteUri);
            Assert.NotEmpty(navigator.GetCookies(Url));

            navigator.ClearCookies(Url);

            Assert.Empty(navigator.GetCookies(Url));
        }

        [Fact]
        public async Task TestGetCookie()
        {
            await navigator.Get(Url.AbsoluteUri);

            var cookies = navigator.GetCookies(Url);

            Assert.Equal(2, cookies.Count);
            Assert.Contains("Foo=Bar; Path=/", cookies);
            Assert.Contains("Key=Value; Path=/", cookies);
        }

        [Fact]
        public async Task TestManualCookiesAreSent()
        {
            navigator.SetCookies(Url, "theme=light", "lang=pt; Path=/; HttpOnly");
            navigator.SetCookies(Url, "theme=dark");

            var response = await navigator.Get(Url.AbsoluteUri);

            Assert.Equal("theme=dark; lang=pt", Assert.Single(response.RequestMessage.Headers.GetValues("Cookie")));
        }

        [Fact]
        public async Task TestServerCookieReplacesManualCookie()
        {
            navigator.SetCookies(Url, "Foo=manual", "theme=dark");

            await navigator.Get(Url.AbsoluteUri);
            var response = await navigator.Get(Url.AbsoluteUri);

            Assert.Equal("theme=dark", Assert.Single(response.RequestMessage.Headers.GetValues("Cookie")));
        }

        [Fact]
        public async Task TestClearedCookiesAreNotSent()
        {
            navigator.SetCookies(Url, "theme=dark");
            navigator.ClearCookies(Url);

            var response = await navigator.Get(Url.AbsoluteUri);

            Assert.False(response.RequestMessage.Headers.Contains("Cookie"));
        }

        [Fact]
        public async Task TestSessionSurvivesLoginWithRedirect()
        {
            using var server = new LoginServer();
            using var session = new RxNavigator(new HttpClient());
            session.SetCookies(server.Url, "theme=dark");

            await session.Get(server.Url + "page");
            await session.Post(server.Url + "login");
            var cookies = await session.Get(server.Url + "home").AsString();

            // The login's cookie is set on a redirect, and must replace the anonymous one
            Assert.Equal("theme=dark; sid=auth", cookies);
        }

        // Local server: /page starts an anonymous session, /login authenticates it and redirects
        // to /home, which replies with the cookies it received.
        private sealed class LoginServer : IDisposable
        {
            private readonly HttpListener listener = new HttpListener();

            public Uri Url { get; }

            public LoginServer()
            {
                var portFinder = new TcpListener(IPAddress.Loopback, 0);
                portFinder.Start();
                Url = new Uri($"http://127.0.0.1:{((IPEndPoint)portFinder.LocalEndpoint).Port}/");
                portFinder.Stop();

                listener.Prefixes.Add(Url.AbsoluteUri);
                listener.Start();
                _ = Serve();
            }

            private async Task Serve()
            {
                while (listener.IsListening)
                {
                    HttpListenerContext context;
                    try
                    {
                        context = await listener.GetContextAsync();
                    }
                    catch (Exception) when (!listener.IsListening)
                    {
                        return;
                    }

                    var response = context.Response;
                    switch (context.Request.Url.AbsolutePath)
                    {
                        case "/page":
                            response.AppendHeader("Set-Cookie", "sid=anon; Path=/");
                            break;
                        case "/login":
                            response.AppendHeader("Set-Cookie", "sid=auth; Path=/");
                            response.StatusCode = (int)HttpStatusCode.Redirect;
                            response.RedirectLocation = Url + "home";
                            break;
                        default:
                            var body = Encoding.UTF8.GetBytes(context.Request.Headers["Cookie"] ?? string.Empty);
                            response.OutputStream.Write(body, 0, body.Length);
                            break;
                    }
                    response.Close();
                }
            }

            public void Dispose() => listener.Close();
        }

        // Always replies with the same two cookies, without using the network.
        private class CookieHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var response = new HttpResponseMessage { RequestMessage = request };
                response.Headers.Add("Set-Cookie", new[] { "Foo=Bar; Path=/", "Key=Value; Path=/" });
                return Task.FromResult(response);
            }
        }
    }
}
