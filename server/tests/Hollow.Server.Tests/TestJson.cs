using System.Text.Json;
using Hollow.Server.Contracts;

namespace Hollow.Server.Tests;

public static class TestJson
{
    public static readonly JsonSerializerOptions Options = HollowJson.Configure(new(JsonSerializerDefaults.Web));
}
