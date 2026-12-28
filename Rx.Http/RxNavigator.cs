using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using Rx.Http.Interceptors;

namespace Rx.Http
{
    public class RxNavigator : RxHttpClient
    {
        private readonly Dictionary<string, HashSet<string>> cookies;

        // Cookies set through SetCookies, by host and name. HttpClient doesn't know them, so the navigator
        // sends them itself. Cookies received from the server are already stored and sent by HttpClient,
        // which also sees the ones set by redirects: sending our copy could repeat an outdated value.
        private readonly Dictionary<string, Dictionary<string, string>> manualCookies;

        public RxNavigator(HttpClient client) : base(client, null)
        {
            RequestInterceptors.Add(new CookieInterceptor(this));
            ResponseInterceptors.Add(new SetCookieInterceptor(this));
            cookies = new Dictionary<string, HashSet<string>>();
            manualCookies = new Dictionary<string, Dictionary<string, string>>();
        }

        public void SetCookies(Uri url, params string[] cookies)
        {
            if (!manualCookies.TryGetValue(url.Host, out var manual))
            {
                manual = new Dictionary<string, string>();
                manualCookies.Add(url.Host, manual);
            }

            foreach (var cookie in cookies)
            {
                manual[GetCookieName(cookie)] = GetCookiePair(cookie);
            }

            StoreCookies(url, cookies);
        }

        internal void ReceiveCookies(Uri url, params string[] cookies)
        {
            // From now on HttpClient sends the value defined by the server
            if (manualCookies.TryGetValue(url.Host, out var manual))
            {
                foreach (var cookie in cookies)
                {
                    manual.Remove(GetCookieName(cookie));
                }
            }

            StoreCookies(url, cookies);
        }

        internal string GetCookieHeader(Uri url)
        {
            return manualCookies.TryGetValue(url.Host, out var manual) ? string.Join("; ", manual.Values) : string.Empty;
        }

        // "name=value; Path=/; HttpOnly" -> "name=value"
        private static string GetCookiePair(string cookie) => cookie.Split(';')[0].Trim();

        private static string GetCookieName(string cookie) => GetCookiePair(cookie).Split('=')[0].Trim();

        private void StoreCookies(Uri url, string[] cookies)
        {
            if (this.cookies.ContainsKey(url.Host))
            {
                var list = GetCookies(url);
                foreach(var cookie in cookies)
                {
                    list.Add(cookie);
                }
            }
            else
            {
                this.cookies.Add(url.Host, new HashSet<string>(cookies));
            }
        }

        public HashSet<string> GetCookies(Uri uri)
        {
            return cookies.ContainsKey(uri.Host) ? cookies[uri.Host] : new HashSet<string>();
        }

        public void ClearAllCookies()
        {
            cookies.Clear();
            manualCookies.Clear();
        }

        public void ClearCookies(Uri uri)
        {
            manualCookies.Remove(uri.Host);
            if (cookies.ContainsKey(uri.Host))
            {
                cookies.Remove(uri.Host);
            }
        }
    }

    internal class CookieInterceptor : RxRequestInterceptor
    {
        private RxNavigator navigator;

        public CookieInterceptor(RxNavigator navigator)
        {
            this.navigator = navigator;
        }

        public void Intercept(RxHttpRequestOptions request)
        {
            var url = new Uri(request.Url);
            var header = navigator.GetCookieHeader(url);
            if (header.Length > 0)
            {
                request.AddHeader("Cookie", header);
            }
        }
    }

    internal class SetCookieInterceptor : RxResponseInterceptor
    {
        private readonly RxNavigator navigator;

        public SetCookieInterceptor(RxNavigator navigator)
        {
            this.navigator = navigator;
        }

        public void Intercept(HttpResponseMessage response)
        {
            if(response.Headers.Any(header => header.Key == "Set-Cookie"))
            {
                var cookies = response.Headers.GetValues("Set-Cookie")
                    .Select(x => x.Trim())
                    .ToArray();

                var uri = response.RequestMessage.RequestUri;
                navigator.ReceiveCookies(uri, cookies);
            }
        }
    }
}