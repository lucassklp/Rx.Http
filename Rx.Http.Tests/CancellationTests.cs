using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Reactive.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Rx.Http.Tests
{
    public class CancellationTests
    {
        private const string Url = "https://example.com/";
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        // Every public overload that takes a CancellationToken, except the ones receiving a RxHttpRequest.
        public static TheoryData<string> Overloads
        {
            get
            {
                var data = new TheoryData<string>();
                foreach (var name in Calls.Keys)
                {
                    data.Add(name);
                }
                return data;
            }
        }

        private static readonly Dictionary<string, Func<RxHttpClient, CancellationToken, Task>> Calls = BuildCalls();

        private static Dictionary<string, Func<RxHttpClient, CancellationToken, Task>> BuildCalls()
        {
            var calls = new Dictionary<string, Func<RxHttpClient, CancellationToken, Task>>();
            foreach (var method in typeof(RxHttpClient).GetMethods())
            {
                var parameters = method.GetParameters();
                if (parameters.Length < 2
                    || parameters[0].ParameterType != typeof(string)
                    || parameters[parameters.Length - 1].ParameterType != typeof(CancellationToken))
                {
                    continue;
                }

                var target = method.IsGenericMethodDefinition ? method.MakeGenericMethod(typeof(SerializerTestModel)) : method;
                calls.Add(method.ToString(), (client, token) =>
                {
                    var arguments = Array.ConvertAll(parameters, parameter => CreateArgument(parameter.ParameterType, token));
                    var result = target.Invoke(client, arguments);
                    return result is IObservable<RxHttpResponse> untyped
                        ? AsTask(untyped)
                        : AsTask((IObservable<SerializerTestModel>)result);
                });
            }
            return calls;
        }

        private static object CreateArgument(Type type, CancellationToken token)
        {
            if (type == typeof(string)) return Url;
            if (type == typeof(CancellationToken)) return token;
            if (type == typeof(HttpMethod)) return HttpMethod.Post;
            if (type == typeof(Action<RxHttpRequestOptions>)) return new Action<RxHttpRequestOptions>(_ => { });
            return new { Name = "test" };
        }

        private static async Task AsTask<T>(IObservable<T> observable) => await observable;

        [Fact]
        public void TestEveryVerbHasCancellableOverloads()
        {
            // Get, Post, Put, Patch, Delete and Request: 4 typed and 4 untyped overloads each
            Assert.Equal(6 * 8, Calls.Count);
        }

        [Theory]
        [MemberData(nameof(Overloads))]
        public async Task TestOverloadCancelsInFlightRequest(string overload)
        {
            var handler = new PendingHandler();
            using var client = new RxHttpClient(new HttpClient(handler), null);
            using var cts = new CancellationTokenSource();

            var request = Calls[overload](client, cts.Token);
            await handler.Started.WaitAsync(Timeout);
            Assert.False(request.IsCompleted);

            cts.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request.WaitAsync(Timeout));
            await handler.Cancelled.WaitAsync(Timeout);
        }

        [Fact]
        public async Task TestAlreadyCancelledTokenDoesNotSendRequest()
        {
            var handler = new PendingHandler();
            using var client = new RxHttpClient(new HttpClient(handler), null);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => AsTask(client.Get(Url, new CancellationToken(true))).WaitAsync(Timeout));

            Assert.False(handler.Started.IsCompleted);
        }

        [Fact]
        public async Task TestCancellationIsDeliveredToOnError()
        {
            var handler = new PendingHandler();
            using var client = new RxHttpClient(new HttpClient(handler), null);
            using var cts = new CancellationTokenSource();
            var error = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);

            using var subscription = client.Get<SerializerTestModel>(Url, cts.Token)
                .Subscribe(_ => { }, exception => error.TrySetResult(exception));
            await handler.Started.WaitAsync(Timeout);
            cts.Cancel();

            Assert.IsAssignableFrom<OperationCanceledException>(await error.Task.WaitAsync(Timeout));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task TestDisposingSubscriptionCancelsRequest(bool withToken)
        {
            var handler = new PendingHandler();
            using var client = new RxHttpClient(new HttpClient(handler), null);
            using var cts = new CancellationTokenSource();
            var notified = false;

            var observable = withToken ? client.Get(Url, cts.Token) : client.Get(Url);
            var subscription = observable.Subscribe(_ => notified = true, _ => notified = true, () => notified = true);
            await handler.Started.WaitAsync(Timeout);
            subscription.Dispose();

            await handler.Cancelled.WaitAsync(Timeout);
            Assert.False(cts.IsCancellationRequested);
            Assert.False(notified);
        }

        [Fact]
        public async Task TestRequestCompletesWhenTokenIsNotCancelled()
        {
            using var client = new RxHttpClient(new HttpClient(new JsonHandler()), null);
            using var cts = new CancellationTokenSource();

            var model = await client.Get<Dictionary<string, string>>(Url, cts.Token);
            cts.Cancel(); // Cancelling after completion has no effect

            Assert.Equal("value", model["key"]);
        }

        // Never responds: the request only ends when its token is cancelled.
        private class PendingHandler : HttpMessageHandler
        {
            private readonly TaskCompletionSource<bool> started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public Task Started => started.Task;
            public Task Cancelled => cancelled.Task;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                started.TrySetResult(true);
                try
                {
                    await Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    cancelled.TrySetResult(true);
                    throw;
                }
                return new HttpResponseMessage(HttpStatusCode.OK);
            }
        }

        private class JsonHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"key\":\"value\"}", Encoding.UTF8, "application/json")
                });
            }
        }
    }
}
