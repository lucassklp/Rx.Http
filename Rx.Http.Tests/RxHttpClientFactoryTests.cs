using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Rx.Http.Extensions;
using Rx.Http.Logging;
using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Rx.Http.Tests
{
    public class RxHttpClientFactoryTests
    {
        private const string Url = "https://example.com/";
        private readonly RecordingLoggerProvider logs = new RecordingLoggerProvider();
        private readonly CountingHandler userHandler = new CountingHandler();

        private ServiceProvider BuildProvider()
        {
            var services = new ServiceCollection();
            services.AddLogging(builder => builder.AddProvider(logs));
            services.AddRxHttpLogger<RxHttpConsoleLogger>();
            services.AddHttpClient("other")
                .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(() => new HttpResponseMessage()));
            services.UseRxHttp(builder => builder
                .AddHttpMessageHandler(() => userHandler)
                .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(() => new HttpResponseMessage())));
            return services.BuildServiceProvider();
        }

        [Fact]
        public async Task TestUserHandlersAreKept()
        {
            using var provider = BuildProvider();

            await provider.GetRequiredService<RxHttpClient>().Get(Url);

            Assert.Equal(1, userHandler.Requests);
        }

        [Fact]
        public async Task TestFactoryLogsAreSuppressedOnlyForRxHttpClient()
        {
            using var provider = BuildProvider();

            await provider.GetRequiredService<RxHttpClient>().Get(Url);
            Assert.Empty(logs.FactoryCategories);

            await provider.GetRequiredService<IHttpClientFactory>().CreateClient("other").GetAsync(Url);
            Assert.NotEmpty(logs.FactoryCategories);
        }

        private class CountingHandler : DelegatingHandler
        {
            public int Requests { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Requests++;
                return base.SendAsync(request, cancellationToken);
            }
        }

        private class RecordingLoggerProvider : ILoggerProvider
        {
            public ConcurrentQueue<string> FactoryCategories { get; } = new ConcurrentQueue<string>();

            public ILogger CreateLogger(string categoryName) => new RecordingLogger(categoryName, FactoryCategories);

            public void Dispose()
            {
                // Nothing to release
            }
        }

        private class RecordingLogger : ILogger
        {
            private readonly string category;
            private readonly ConcurrentQueue<string> factoryCategories;

            public RecordingLogger(string category, ConcurrentQueue<string> factoryCategories)
            {
                this.category = category;
                this.factoryCategories = factoryCategories;
            }

            public IDisposable BeginScope<TState>(TState state) => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
            {
                // Category prefix of the logs HttpClientFactory writes for each request
                if (category.StartsWith("System.Net.Http.HttpClient."))
                {
                    factoryCategories.Enqueue(category);
                }
            }
        }
    }
}
