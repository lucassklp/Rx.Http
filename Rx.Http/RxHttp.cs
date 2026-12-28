using Rx.Http.MediaTypes;
using Rx.Http.MediaTypes.Abstractions;
using Rx.Http.Serializers;
using Rx.Http.Serializers.Interfaces;

namespace Rx.Http
{
    public static class RxHttp
    {
        public static class Default
        {
            // Uses System.Text.Json by default. Call UseNewtonsoftJson(), or set these properties to
            // custom implementations, to change it library-wide.
            public static ITwoWaysSerializable Serializable { get; set; } = new NativeJsonSerializer();
            public static IHttpMediaTypeSerializer RequestMediaType { get; set; } = new JsonHttpMediaType(new NativeJsonSerializer());
            public static IHttpMediaTypeDeserializer ResponseMediaType { get; set; } = new JsonHttpMediaType(new NativeJsonSerializer());

            /// <summary>
            /// Uses Newtonsoft.Json as the default serializer for the whole process.
            /// Call it once, at application startup: requests already created are not affected.
            /// </summary>
            public static void UseNewtonsoftJson() => UseJson(new NewtonsoftJsonSerializer());

            /// <summary>
            /// Uses System.Text.Json, the library's default, as the default serializer for the whole process.
            /// Call it once, at application startup: requests already created are not affected.
            /// </summary>
            public static void UseSystemTextJson() => UseJson(new NativeJsonSerializer());

            private static void UseJson(ITwoWaysSerializable serializer)
            {
                var mediaType = new JsonHttpMediaType(serializer);
                Serializable = serializer;
                RequestMediaType = mediaType;
                ResponseMediaType = mediaType;
            }
        }
    }
}
