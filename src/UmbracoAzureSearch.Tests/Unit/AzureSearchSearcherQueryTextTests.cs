using Azure.Search.Documents.Models;

namespace UmbracoAzureSearch.Tests.Unit;

[TestFixture]
public class AzureSearchSearcherQueryTextTests
{
    private const string IndexAlias = "unit-test-index";

    private static async Task<string?> SearchTextAsync(string? query, SearchQueryType queryType = SearchQueryType.Simple)
    {
        var service = new FakeSearchService();

        await service.CreateSearcher().SearchAsync(IndexAlias, query: query, culture: "en-US", queryType: queryType);

        return service.LastSearchBody().GetProperty("search").GetString();
    }

    [TestCase("joueurs", "joueurs | joueurs*")]
    [TestCase("Germain", "Germain | Germain*")]
    public async Task SearchesASingleWordAsTheAnalyzedTermOrAPrefix(string query, string expected)
        => Assert.That(await SearchTextAsync(query), Is.EqualTo(expected));

    [TestCase("Saint-Germain")]
    [TestCase("L'Équipe")]
    public async Task SearchesAPunctuatedWordAsTyped(string query)
        => Assert.That(await SearchTextAsync(query), Is.EqualTo(query));

    [Test]
    public async Task SearchesSeveralWordsAsTyped()
        => Assert.That(await SearchTextAsync("équipe féminine"), Is.EqualTo("équipe féminine"));

    [TestCase(null)]
    [TestCase(" ")]
    public async Task SearchesEverythingWithoutAQuery(string? query)
        => Assert.That(await SearchTextAsync(query), Is.EqualTo("*"));

    [Test]
    public async Task KeepsOnlyThePrefixInTheFullLuceneSyntax()
        => Assert.That(await SearchTextAsync("joueurs", SearchQueryType.Full), Is.EqualTo("joueurs*"));
}
