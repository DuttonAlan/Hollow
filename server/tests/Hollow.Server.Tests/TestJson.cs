using System.Text.Json;
using Hollow.Server.Api;

namespace Hollow.Server.Tests;

public static class TestJson
{
    public static readonly JsonSerializerOptions Options = HollowJson.Configure(new(JsonSerializerDefaults.Web));
}
