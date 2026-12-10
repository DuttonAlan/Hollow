using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hollow.Server.Contracts;

public static class HollowJson
{
    /// <summary>
    /// JSON settings shared by the HTTP API and the gateway: camelCase names and camelCase enum strings.
    /// </summary>
    public static JsonSerializerOptions Configure(JsonSerializerOptions options)
    {
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }
}
