using Newtonsoft.Json;
using Rx.Http.MediaTypes;
using Rx.Http.MediaTypes.Abstractions;
using Rx.Http.Serializers;
using Rx.Http.Serializers.Interfaces;
using System;
using System.Net;
using System.Net.Http;
using System.Reactive.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Rx.Http.Tests
{
    // RxHttp.Default is global state, so these tests can't run in parallel with any other.
    [CollectionDefinition(nameof(RxHttpDefaultsCollection), DisableParallelization = true)]
    public class RxHttpDefaultsCollection
    {
    }

    [Collection(nameof(RxHttpDefaultsCollection))]
    public class RxHttpDefaultsTests : IDisposable
    {
        private readonly ITwoWaysSerializable originalSerializable = RxHttp.Default.Serializable;
        private readonly IHttpMediaTypeSerializer originalRequestMediaType = RxHttp.Default.RequestMediaType;
        private readonly IHttpMediaTypeDeserializer originalResponseMediaType = RxHttp.Default.ResponseMediaType;

        public void Dispose()
        {
            RxHttp.Default.Serializable = originalSerializable;
            RxHttp.Default.RequestMediaType = originalRequestMediaType;
            RxHttp.Default.ResponseMediaType = originalResponseMediaType;
        }

        [Fact]
        public void TestDefaultSerializableIsNativeJson()
        {
            Assert.IsType<NativeJsonSerializer>(RxHttp.Default.Serializable);
        }

        [Fact]
        public void TestDefaultRequestAndResponseMediaTypesAreJson()
        {
            Assert.IsType<JsonHttpMediaType>(RxHttp.Default.RequestMediaType);
            Assert.IsType<JsonHttpMediaType>(RxHttp.Default.ResponseMediaType);
        }

        [Fact]
        public void TestUseNewtonsoftJsonReplacesAllDefaults()
        {
            RxHttp.Default.UseNewtonsoftJson();

            Assert.IsType<NewtonsoftJsonSerializer>(RxHttp.Default.Serializable);
            AssertMediaTypesWereReplaced();
        }

        [Fact]
        public void TestUseSystemTextJsonReplacesAllDefaults()
        {
            RxHttp.Default.Serializable = new XmlSerializer();
            RxHttp.Default.RequestMediaType = null;
            RxHttp.Default.ResponseMediaType = null;

            RxHttp.Default.UseSystemTextJson();

            Assert.IsType<NativeJsonSerializer>(RxHttp.Default.Serializable);
            AssertMediaTypesWereReplaced();
        }

        [Fact]
        public async Task TestUseNewtonsoftJsonRespectsJsonProperty()
        {
            RxHttp.Default.UseNewtonsoftJson();

            var (requestBody, response) = await Send();

            Assert.Equal("{\"custom_name\":\"sent\"}", requestBody);
            Assert.Equal("received", response.Name);
        }

        [Fact]
        public async Task TestUseSystemTextJsonRestoresDefaultBehavior()
        {
            RxHttp.Default.UseNewtonsoftJson();
            RxHttp.Default.UseSystemTextJson();

            var (requestBody, response) = await Send();

            // System.Text.Json ignores Newtonsoft's attributes
            Assert.Equal("{\"Name\":\"sent\"}", requestBody);
            Assert.Null(response.Name);
        }

        private void AssertMediaTypesWereReplaced()
        {
            Assert.IsType<JsonHttpMediaType>(RxHttp.Default.RequestMediaType);
            Assert.IsType<JsonHttpMediaType>(RxHttp.Default.ResponseMediaType);
            Assert.NotSame(originalRequestMediaType, RxHttp.Default.RequestMediaType);
            Assert.NotSame(originalResponseMediaType, RxHttp.Default.ResponseMediaType);
        }

        private static async Task<(string RequestBody, AnnotatedModel Response)> Send()
        {
            var handler = new RecordingHandler("{\"custom_name\":\"received\"}");
            using var client = new RxHttpClient(new HttpClient(handler), null);
            var response = await client.Post<AnnotatedModel>("https://example.com/", new AnnotatedModel { Name = "sent" });
            return (handler.RequestBody, response);
        }

        private class AnnotatedModel
        {
            [JsonProperty("custom_name")]
            public string Name { get; set; }
        }

        private class RecordingHandler : HttpMessageHandler
        {
            private readonly string responseBody;

            public string RequestBody { get; private set; }

            public RecordingHandler(string responseBody)
            {
                this.responseBody = responseBody;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
                };
            }
        }
    }
}
