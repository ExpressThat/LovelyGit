namespace LovelyGit.Tests.Data;

// Each fixture owns its database. Limit simultaneous saved-tab integration
// classes to two within xUnit's existing worker pool.
[CollectionDefinition(Name)]
public sealed class SavedCheckoutCollection
{
    public const string Name = "Saved checkout commands";
}

[CollectionDefinition(Name)]
public sealed class SavedCommandCollection
{
    public const string Name = "Native commands on saved checkouts";
}
