using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Xunit;

namespace Rx.Http.Tests
{
    public class NavigatorTests
    {
        private static readonly Uri Url = new Uri("https://postman-echo.com/");
        private readonly RxNavigator navigator;

        public NavigatorTests()
        {
            navigator = new RxNavigator(new HttpClient());
        }

        [Fact]
        public async Task TestCleanCookie()
        {
            await ReceiveCookie("Foo=Bar; Path=/");
            Assert.NotEmpty(navigator.GetCookies(Url));

            navigator.ClearCookies(Url);

            Assert.Empty(navigator.GetCookies(Url));
        }

        [Fact]
        public async Task TestGetCookie()
        {
            await ReceiveCookie("Foo=Bar; Path=/");
            await ReceiveCookie("Key=Value; Path=/");

            var cookies = navigator.GetCookies(Url);

            Assert.Contains("Foo=Bar; Path=/", cookies);
            Assert.Contains("Key=Value; Path=/", cookies);
        }

        [Fact]
        public async Task TestManualCookiesAreSent()
        {
            navigator.SetCookies(Url, "theme=light", "lang=pt; Path=/; HttpOnly");
            navigator.SetCookies(Url, "theme=dark");

            var sent = await GetSentCookies();

            Assert.Equal("dark", sent["theme"]);
            Assert.Equal("pt", sent["lang"]);
        }

        [Fact]
        public async Task TestServerCookieReplacesManualCookie()
        {
            navigator.SetCookies(Url, "Foo=manual", "theme=dark");

            await ReceiveCookie("Foo=Bar; Path=/");
            var sent = await GetSentCookies();

            Assert.Equal("Bar", sent["Foo"]);
            Assert.Equal("dark", sent["theme"]);
        }

        [Fact]
        public async Task TestClearedCookiesAreNotSent()
        {
            navigator.SetCookies(Url, "theme=dark");
            navigator.ClearCookies(Url);

            Assert.DoesNotContain("theme", await GetSentCookies());
        }

        [Fact]
        public async Task TestCookieSetOnRedirectReplacesPreviousOne()
        {
            await ReceiveCookie("sid=anonymous; Path=/");

            // Sets the cookie and redirects, like most login pages
            var response = await navigator.Get(Url + "cookies/set", options => options.AddQueryString("sid", "authenticated"));
            response.EnsureSuccessStatusCode();

            Assert.Equal("authenticated", (await GetSentCookies())["sid"]);
        }

        // Makes the server reply with the given Set-Cookie header, without redirecting
        private async Task ReceiveCookie(string cookie)
        {
            var response = await navigator.Get(Url + "response-headers", options => options.AddQueryString("Set-Cookie", cookie));
            response.EnsureSuccessStatusCode();
        }

        // The cookies the server receives from the navigator
        private async Task<Dictionary<string, string>> GetSentCookies()
        {
            return (await navigator.Get<CookiesResponse>(Url + "cookies")).Cookies;
        }

        private class CookiesResponse
        {
            public Dictionary<string, string> Cookies { get; set; }
        }
    }
}
