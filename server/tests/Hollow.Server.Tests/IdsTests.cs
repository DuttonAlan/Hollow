using Hollow.Server.Infrastructure.Data;

namespace Hollow.Server.Tests;

public sealed class IdsTests
{
    [Fact]
    public void Ids_are_version_7_and_sort_by_creation_order()
    {
        var ids = Enumerable.Range(0, 1000).Select(_ => Ids.New()).ToList();

        Assert.All(ids, id => Assert.Equal(7, id.Version));
        // Guid.CompareTo orders the same way Postgres orders uuid values for v7 IDs.
        Assert.Equal(ids, ids.Order().ToList());
    }
}
