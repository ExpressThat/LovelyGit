namespace LovelyGit.Tests.Data;

// Keep the saved-tab database integrations sequential with one another.
// Each owns its database, so other collections can run at the same time.
[CollectionDefinition(Name)]
public sealed class SavedCheckoutCollection
{
    public const string Name = "Saved checkout commands";
}
