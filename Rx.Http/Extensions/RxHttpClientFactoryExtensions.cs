using System;
using Microsoft.Extensions.DependencyInjection;

namespace Rx.Http.Extensions
{
    public static class RxHttpClientFactoryExtensions
    {
        public static IServiceCollection UseRxHttp(this IServiceCollection services)
        {
            AddRxHttpClient(services);
            return services;
        }

        public static IServiceCollection UseRxHttp(this IServiceCollection services, Action<IHttpClientBuilder> httpClientBuiderOptions)
        {
            httpClientBuiderOptions.Invoke(AddRxHttpClient(services));
            return services;
        }

        // RxHttpLogger already logs RxHttpClient's requests, so HttpClientFactory's own logs are turned
        // off. This only affects this client, and keeps the handlers and loggers added by the application.
        private static IHttpClientBuilder AddRxHttpClient(IServiceCollection services)
        {
            return services.AddHttpClient<RxHttpClient>().RemoveAllLoggers();
        }
    }
}
