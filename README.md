<p align="center">
  <img src="Resources/rx.http.mini.png">
</p>
<p align="center">
    <img alt="nuget" src="https://img.shields.io/nuget/dt/Rx.Http.svg">
    <a href="https://app.codacy.com/gh/lucassklp/Rx.Http/dashboard?utm_source=gh&utm_medium=referral&utm_content=&utm_campaign=Badge_grade"><img src="https://app.codacy.com/project/badge/Grade/7c601dd4b916430e982b5726afb7bd3c"/></a>
  <a href="https://app.codacy.com/gh/lucassklp/Rx.Http/dashboard?utm_source=gh&utm_medium=referral&utm_content=&utm_campaign=Badge_coverage"><img src="https://app.codacy.com/project/badge/Coverage/7c601dd4b916430e982b5726afb7bd3c"/></a>
    <img alt="nuget version" src="https://img.shields.io/nuget/v/Rx.Http.svg">
</p>

A lightweight library that is inpired in [Angular 2+ Http Client](https://angular.io/guide/http) built on top of [.NET Http Client](https://docs.microsoft.com/pt-br/dotnet/api/system.net.http.httpclient) that help programmers to make asynchronous http requests.

# Installation

If you are using Package Manager:

```bash
Install-Package Rx.Http -Version 3.0.0
```

If you are using .NET CLI

```bash
dotnet add package Rx.Http --version 3.0.0
```

## Supported .NET versions

| Platform | Build used |
| --- | --- |
| .NET 6, 7, 8, 9 and 10 | Dedicated build for each version |
| .NET 11 and later | `net10.0` |
| .NET Framework 4.6.2 and later | `net462` |
| .NET Core 2.0 to 3.1, .NET 5 and other .NET Standard 2.0 platforms | `netstandard2.0` |

Microsoft no longer supports some of these versions. On .NET Core 2.0 to 3.1 and .NET 5, the build may warn that dependencies such as `System.Text.Json` were not tested with them.

Upgrading from 2.x? See [Migrating to 3.0](#migrating-to-30).

## Example of use

```csharp
using Rx.Http;
using System.Reactive.Linq;

public class Program
{
    public static async void Main()
    {
        //Initialize the RxHttpClient
        var http = RxHttpClient.Create();

        //Retrieve a list of To-Do item and print the title of each element asynchronously
        http.Get<List<Todo>>("https://jsonplaceholder.typicode.com/todos/").Subscribe(items => {
            items.ForEach(item => Console.WriteLine(item.title));
        });

        //Making the same request using await
        List<Todo> response = await http.Get<List<Todo>>("https://jsonplaceholder.typicode.com/todos/");
    }
}
```

### Options

You can setup your request by using options. It make possible you set **query strings, headers** and **your custom serializer and deserializer for your request and response**.

#### Let's dive in options

```csharp
http.Get<List<Todo>>("https://jsonplaceholder.typicode.com/todos/", options =>
{
    options.AddHeader(new {
            Authorization = "Bearer <token>"
            Accept = "application/json"
        })
        .AddQueryString(new {
            name = "John Doe",
            index = 1
        });
});
```

### Cancellation

Every request method has an overload that takes a `CancellationToken` as its last parameter:

```csharp
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));

try
{
    var todos = await http.Get<List<Todo>>("https://jsonplaceholder.typicode.com/todos/", cts.Token);
}
catch (OperationCanceledException)
{
    // The token was cancelled before the response arrived
}
```

With `Subscribe`, the cancellation reaches the `onError` callback as an `OperationCanceledException`. It is not wrapped in a `RxHttpRequestException`.

Disposing the subscription also cancels the in-flight request. In this case no callback is called:

```csharp
var subscription = http.Get<List<Todo>>("https://jsonplaceholder.typicode.com/todos/")
    .Subscribe(todos => Console.WriteLine(todos.Count));

subscription.Dispose(); // Aborts the request if it is still running
```

### HttpMediaType

The media type represents a interface that is used to translate a mime type to a object (serializing and deserializing).

It's called when you provide a type when you call a request like that:
```csharp
var url = "https://myapi.com/names/";
var parameters = new 
{
    Name = "Lucas"
};
http.Post<List<string>>(url, parameters)
//       ^^^^^^^^^^^^^
```

In this example, you're sending an object which contains a property "Name" and a value "Lucas" and you're expecting to receive a `List<string>` from server.

Suppose that the server only does accept XML and reply the request using the CSV format. So, we have to convert the "parameter" object to XML and convert the server reply to `List<string>` right? That's why we have the interfaces *IHttpMediaTypeSerializer* and *IHttpMediaTypeDeserializer*.

You could create **XmlHttpMediaType** and **CsvHttpMediaType** which implements **IHttpMediaTypeSerializer** and **IHttpMediaTypeDeserializer** to solve this issue. The final code would be like that.

```csharp
var url = "https://myapi.com/names/";
var parameters = new 
{
    Name = "Lucas"
};
http.Get<List<string>>(url, parameters, options =>
{
    options.SetRequestMediaType(new XmlHttpMediaType())
        .SetResponseMediaType(new CsvHttpMediaType())
});
```

**RequestMediaType** is used to serialize your body content when you are making a request. It's only called when you provide type on Generic. **By default is used JsonHttpMediaType**

**ResponseMediaType** is used to deserialize the response from server. **By default is used JsonHttpMediaType**


## Consumers

A consumer is defined as a service that have common behavior for the requests. You can encapsulate the logic of all those requests in a easy way.
The main advantage of using consumers is to abstract the HTTP request and its implementation details, and only work with the results from it. The concept is very similar to [FeignClient interface](https://cloud.spring.io/spring-cloud-netflix/multi/multi_spring-cloud-feign.html) from Spring Cloud

### Interceptors

The interceptors are a pre-processing unit that changes the request before it happens. It can be usefull set a standard for all requests.

### Example of use

In this example, we need to provide the api key for all requests to [The Movie Database API](https://developers.themoviedb.org/3/)

The code above shows how to use Consumers and Interceptors.

```csharp
    public class TheMovieDatabaseConsumer : RxHttpClient
    {
        public TheMovieDatabaseConsumer(HttpClient httpClient): base(httpClient, null)
        {
            httpClient.BaseAddress = new Uri(@"https://api.themoviedb.org/3/");
            RequestInterceptors.Add(new TheMovieDatabaseInterceptor());
        }

        public IObservable<Movies> ListMovies() => Get<Movies>("movie/popular");
    }

    internal class TheMovieDatabaseInterceptor : RxRequestInterceptor
    {
        public void Intercept(RxHttpRequestOptions request)
        {
            request.AddQueryString("api_key", "eb7b25db28349bd4eef1498a5be9842f");
        }
    }
```

## RxHttpRequestException

This exception is threw when the server reply with a HTTP Status different of 2xx. There's two ways to handle this exception:

```csharp
    var url = @"https://jsonplaceholder.typicode.com/this_page_dont_exist_hehehe/";

    //With traditional try-catch block
    try
    {
        var todos = await http.Get<List<Todo>>(url);
    }
    catch(RxHttpRequestException ex)
    {
        RxHttpResponse response = ex.Response;
        //...
    }

    //Or using reactive way
    http.Get<List<Todo>>(url).Subscribe(response =>
    {
        //...
    }, exception =>
    {
        RxHttpResponse response = (exception as RxHttpRequestException)?.Response;
        //...
    })

```

The exception is also thrown when the response can't be deserialized. In both cases you can read the response body:

```csharp
var body = await ex.Response.Content.ReadAsStringAsync();
```

## Working with Dependency Injection

Is strongly recommended to use [DI (Dependency Injection)](https://docs.microsoft.com/en-us/aspnet/core/fundamentals/dependency-injection) with Rx.Http, because of [HttpClientFactory](https://docs.microsoft.com/en-us/dotnet/architecture/microservices/implement-resilient-applications/use-httpclientfactory-to-implement-resilient-http-requests), that improves HttpClient performance. For that, you must do the following:

```csharp
public void ConfigureServices(ServiceCollection services)
{
    services.UseRxHttp();
    services.AddRxHttpLogger<RxHttpDefaultLogger>(); // Required: RxHttpClient depends on a RxHttpLogger
    services.AddSingleton<JsonPlaceHolderConsumer>();
}
```

To customize the underlying `HttpClient`, for example with your own `DelegatingHandler`, pass a configuration to `UseRxHttp`:

```csharp
services.AddTransient<MyAuthenticationHandler>();
services.UseRxHttp(builder => builder.AddHttpMessageHandler<MyAuthenticationHandler>());
```

## Logging

You can implement your own custom logging mechanism by implementing the interface RxHttpLogger.
If your logger throws an exception, the request is not affected: the failure is only reported to `System.Diagnostics.Trace`.

We provide a built-in logging mechanism called "RxHttpDefaultLogger". In case you don't have [Microsoft.Extensions.Logging](https://www.nuget.org/packages/Microsoft.Extensions.Logging/) added on your project you can use RxHttpConsoleLogger

Here is a example that show how to use RxHttpDefaultLogger mechanism. If you have a custom logging mechanism you must replace RxHttpDefaultLogging for your class implementation.

```csharp
private static void ConfigureServices(ServiceCollection services)
{
    services.AddRxHttpLogger<RxHttpDefaultLogger>();
}
```

## Global Settings

JSON is handled by `System.Text.Json` (`NativeJsonSerializer`) by default. To use Newtonsoft.Json instead, call:

```csharp
RxHttp.Default.UseNewtonsoftJson();
```

`RxHttp.Default.UseSystemTextJson()` switches back to the default.

:warning: These settings are static: they apply to **the whole process**, including every `RxHttpClient` and consumer. Call these methods once, at application startup (for example, at the beginning of `Program.cs`), before making any request.

For other formats, set `RxHttp.Default.RequestMediaType` and `RxHttp.Default.ResponseMediaType` to your own implementations. To change a single request, use `SetRequestMediaType` and `SetResponseMediaType` in its [options](#options).

## Save response to file (Download)

You can also download a file using Rx.Http with a code like that:

```csharp
var fileName = $"mysql-installer-web-community-8.0.22.0.msi";
var directory = Directory.GetCurrentDirectory();
var path = Path.Combine(directory, fileName);
await http.Get($@"https://dev.mysql.com/get/Downloads/MySQLInstaller/{fileName}")
    .ToFile(path); // Save response to path (download)
```


## Navigator
The navigator works like a RxHttpClient, but it manage cookies automatically. This is useful when you want to keep session information when you make your requests. Suppose that *mysite* handles the session with cookies and you want to keep your session, so you can do like that:

```csharp
var navigator = RxNavigator.Create();
navigator.Post("https://www.mysite.com/login", new 
{
    Login = "myLogin",
    Password = "myPass"
});

navigator.Post("https://www.mysite.com/create/task", new 
{
    Title = "myTitle",
    Description = "myDescription",
    Date = DateTime.Now
});
```

Note that you did nothing about cookies but could call the endpoint to create a new task using this session.

You can also add your own cookies with `SetCookies`:

```csharp
var navigator = new RxNavigator(new HttpClient());
navigator.SetCookies(new Uri("https://www.mysite.com"), "theme=dark");
```

Cookies received from the server are kept by the `HttpClient`, so don't disable `UseCookies` in its handler.

## Convert to HTML Document
Suppose that you need to get a specific value from a HTML Element (for example, a label, a link or a div). Rx.Http is integrated with [HtmlAgilityPack.NetCore](https://html-agility-pack.net/). It can be done by calling the Extension Method called `AsHtmlDocument()`. 

:fire: **Pro Tip:** It can be used with `RxNavigator` to automatize some tasks!


## Migrating to 3.0

- **`System.Text.Json` is the default serializer.** Newtonsoft attributes such as `[JsonProperty]` are ignored; use `[JsonPropertyName]` instead, or call `RxHttp.Default.UseNewtonsoftJson()` to keep using Newtonsoft.Json. The call affects the whole process and must be made at application startup. See [Global Settings](#global-settings).
- **`SingleObservable` was removed.** Use `Observable.FromAsync` from System.Reactive instead.
- **`AsString()` now extends `IObservable<RxHttpResponse>`** instead of `IObservable<HttpResponseMessage>`, so it can be chained directly: `http.Get(url).AsString()`.
- **Responses are disposed after being consumed** by `AsString()`, `ToFile()`, `AsHtmlDocument()` and successful typed requests. In particular, the body of the response returned by `ToFile()` can't be read again. The response in `RxHttpRequestException` is not disposed, so its body remains readable.

### Roadmap

#### Version 1.x

 * [x] **Reactive GET, POST, PUT DELETE Http Methods**
 * [x] **Built-in JSON serializing and deserializing (using Newtonsoft.Json)**
 * [x] **Support for custom serializing and deserializing**
 * [x] **Logging**
 * [x] **Consumers and Interceptors implementation**
 * [x] **Error handling**
 * [x] **Native support for x-www-form-urlencoded and form-data**

#### Version 2.x
 * [x] **Global settings**
 * [x] **ASP.Net Core native integration (Dependency Injection)**
 * [x] **Save response to file (download)**
 * [x] **Provide a alternative for built-in Json serializer: System.Text.Json.JsonSerializer of .NET Core 3**

#### Version 3.x
 * [x] **Cancellation token support**
 * [x] **System.Text.Json as the default JSON serializer**
 * [x] **Dedicated builds for .NET Framework 4.6.2 and .NET 6 to 10**
 