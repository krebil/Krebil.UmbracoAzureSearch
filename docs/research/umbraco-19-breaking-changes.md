# Umbraco 19 breaking changes for the package

Research for issue #102 on map #101 ("Support Umbraco 19").

## Question

Which APIs that the package uses changed or were removed between Umbraco 18 with Umbraco.Cms.Search 18.2.0, and Umbraco 19 with the Search code in the CMS? Which package files do the changes hit, and how large is each fix?

## Sources

| Source | Version | Reference |
| --- | --- | --- |
| Package | `main` at `e92f94b` | `src/UmbracoAzureSearch`, `src/UmbracoAzureSearch.Tests` |
| Umbraco.Cms.Search (standalone) | tag `v18.2.0` (`a2fcf96`) | https://github.com/umbraco/Umbraco.Cms.Search |
| Umbraco CMS | tag `release-19.0.0` (`06aa5d9c15f`) | local clone `../Umbraco-CMS` |
| NuGet | `Umbraco.Cms.Search.Core` 19.0.0 nuspec | https://api.nuget.org/v3-flatcontainer/umbraco.cms.search.core/19.0.0/umbraco.cms.search.core.nuspec |
| Umbraco docs | `19/umbraco-cms/get-started/upgrading-and-migrating/version-specific.md` | https://github.com/umbraco/UmbracoDocs |

Method: I listed every public type in `Umbraco.Cms.Search.Core` 18.2.0, found the types that the package uses, found each type in the 19.0.0 CMS source, and compared the two files without comments, `using` lines and `namespace` lines. I did not compile the package against Umbraco 19. No .NET 11 SDK is installed on this machine.

Paths in the CMS repo are relative to `src/` at `release-19.0.0`. Paths in the standalone repo are relative to `src/` at `v18.2.0`.

## Summary

The port is mostly mechanical. The provider contracts kept their shape. They moved to new namespaces, and the indexer and searcher methods got a `CancellationToken`. The larger risk is at run time. Every Umbraco 19 site now has the Examine provider, and the package must win the registration against it. One Examine background job can also start Azure rebuilds after each start. These two items need a decision before the port.

## Breaking changes

Size: trivial is a mechanical edit. Small is a contained code change with tests. Redesign changes how the package works.

| # | Change | Package files | Size |
| --- | --- | --- | --- |
| 1 | Target framework is `net11.0`. Umbraco packages are `[19.0.0,20.0.0)`. | `UmbracoAzureSearch.csproj`, `UmbracoAzureSearch.Tests.csproj`, `.github/workflows/tests.yml`, `.github/workflows/release-nuget.yml` | trivial |
| 2 | Search abstractions moved from the `Umbraco.Cms.Search.Core` assembly to `Umbraco.Core`, with new namespaces | 15 files in `src/UmbracoAzureSearch`, 39 files in the tests | trivial |
| 3 | `Constants.IndexAliases` and `Constants.FieldNames` moved to `Umbraco.Cms.Core.Constants.Search` | `ServiceCollectionExtensions.cs`, `EnsureIndicesNotificationHandler.cs`, `RebuildIndicesNotificationHandler.cs`, `AzureSearchIndexOptionsValidator.cs`, `IndexSchema.cs` | trivial |
| 4 | `GuidExtensions.AsKeyword` moved to namespace `Umbraco.Cms.Core.Extensions` | `DocumentMapper.cs`, `AzureSearchIndexer.cs`, `AzureSearchSearcher.cs` | trivial |
| 5 | `IIndexer` methods have a required `CancellationToken` | `AzureSearchIndexer.cs`, `IAzureSearchIndexer.cs`, test call sites | small |
| 6 | `ISearcher.SearchAsync` has `CancellationToken cancellationToken = default` | `AzureSearchSearcher.cs`, `IAzureSearchSearcher.cs` | small |
| 7 | `IIndexDocumentService` methods have a required `CancellationToken` | `AzureSearchIndexManager.cs`, `AzureSearchZeroDowntimeRebuildTests.cs` | trivial |
| 8 | The Examine provider is part of every Umbraco 19 site and registers the same index aliases | `ServiceCollectionExtensions.cs`, `README.md` | small, needs a decision |
| 9 | The Examine `IndexRebuildJob` rebuilds every registered index that has no Lucene index | `ServiceCollectionExtensions.cs` or a new composer | small, needs a decision (verify first) |
| 10 | New `Umb_Elements` index for library elements | `ServiceCollectionExtensions.cs`, `EnsureIndicesNotificationHandler.cs`, `AzureSearchIndexOptionsValidator.cs`, `UmbracoContentSource.cs`, `README.md` | small |
| 11 | `Umb_Name` has keywords next to `TextsR1` | `IndexSchema.cs`, `AzureSearchIndexOptionsValidator.cs` | trivial |
| 12 | Member documents get five new system fields, and external members are indexed | `AzureSearchIndexOptionsValidator.cs`, `RebuildWrites.cs` (verify), docs | small |
| 13 | NuGet references: abstractions come from `Umbraco.Cms.Core`. `Umbraco.Cms.Search.Core` 19.0.0 still exists. | `UmbracoAzureSearch.csproj` | trivial |
| 14 | Delivery API, backoffice search and `IPublishedContentQuery.Search` run on Umbraco Search by default | none (test only) | trivial |
| 15 | The Delivery API indexer skips `ISystemContentIndexHandler` handlers, not a namespace | `ConfigureIndexHandlerFields.cs` | trivial (optional) |
| 16 | Test project references | `UmbracoAzureSearch.Tests.csproj`, `AzureSearchTestBase.cs` | trivial |

### 1. Target framework

- Umbraco 19 runs on .NET 11. All projects must target `net11.0` (docs, `version-specific.md`, "Install .NET 11").
- The `Umbraco.Cms.Search.Core` 19.0.0 nuspec has one dependency group, `net11.0`, with `Umbraco.Cms.Infrastructure [19.0.0, 20.0.0)`.
- Both workflows call `actions/setup-dotnet@v4` with no `dotnet-version`. Add `dotnet-version: 11.0.x`.
- `Azure.Search.Documents` 12.1.0-beta.2 has no .NET 11 issue that I know of. The newest version on NuGet is 12.2.0-beta.1.

### 2. Namespaces of the search abstractions

In 19, `Umbraco.Cms.Search.Core/CLAUDE.md` says that the interfaces and models live in `Umbraco.Core/Search`. The types kept their names and members, except for the items below. Namespace map for the types that the package uses:

| 18.2.0 namespace | 19.0.0 namespace | Types the package uses |
| --- | --- | --- |
| `Umbraco.Cms.Search.Core.Services` | `Umbraco.Cms.Core.Search` | `IIndexer`, `ISearcher` |
| `Umbraco.Cms.Search.Core.Services.ContentIndexing` | `Umbraco.Cms.Core.Search.Indexing` | `IContentIndexer`, `IContentIndexingService`, `IIndexDocumentService`, `IOriginProvider`, `IDraftContentChangeStrategy`, `IPublishedContentChangeStrategy` |
| `Umbraco.Cms.Search.Core.Models.Indexing` | `Umbraco.Cms.Core.Search.Indexing` | `IndexField`, `IndexValue`, `IndexMetadata`, `HealthStatus`, `Variation`, `ContentProtection` |
| `Umbraco.Cms.Search.Core.Models.Persistence` | `Umbraco.Cms.Core.Search.Indexing` | `IndexDocument` (tests only) |
| `Umbraco.Cms.Search.Core.Models.Searching` | `Umbraco.Cms.Core.Search.Querying` | `Document`, `SearchResult`, `AccessContext` |
| `Umbraco.Cms.Search.Core.Models.Searching.Filtering` | `Umbraco.Cms.Core.Search.Querying.Filtering` | `Filter` and all filter types |
| `Umbraco.Cms.Search.Core.Models.Searching.Faceting` | `Umbraco.Cms.Core.Search.Querying.Faceting` | `Facet`, `FacetResult` and all facet types |
| `Umbraco.Cms.Search.Core.Models.Searching.Sorting` | `Umbraco.Cms.Core.Search.Querying.Sorting` | `Sorter` and all sorter types |
| `Umbraco.Cms.Search.Core.Configuration` | `Umbraco.Cms.Core.Search.Configuration` | `IndexOptions` |
| `Umbraco.Cms.Search.Core.Notifications` | `Umbraco.Cms.Core.Notifications` | `IndexRebuildCompletedNotification` |
| `Umbraco.Cms.Search.Core.Extensions` | `Umbraco.Cms.Core.Extensions` | `AsKeyword` |

`AddSearchCore` stays in `Umbraco.Cms.Search.Core.DependencyInjection` (`Umbraco.Cms.Search.Core/DependencyInjection/UmbracoBuilderExtensions.cs`). It is now idempotent.

Name clash to watch: `Umbraco.Core` has both `Umbraco.Cms.Core.Search.Indexing.IndexField` and `Umbraco.Cms.Core.DeliveryApi.IndexField`. No package file imports both namespaces and uses `IndexField` today. The CMS uses an alias for this case (`Umbraco.Cms.Api.Delivery/Indexing/DeliveryApiContentIndexer.cs`).

Files in `src/UmbracoAzureSearch` with a `using Umbraco.Cms.Search...` line: `AzureSearchIndexBuilder.cs`, `AzureSearchIndexStartupCheck.cs`, `ConfigureIndexHandlerFields.cs`, `ServiceCollectionExtensions.cs`, `KeywordAnyFilter.cs`, `RebuildIndicesNotificationHandler.cs`, `ZeroDowntimeRebuildHandler.cs`, `AzureSearchIndexManager.cs`, `IndexSchema.cs`, `AzureSearchIndexer.cs`, `DocumentMapper.cs`, `IAzureSearchIndexer.cs`, `IndexFieldMapping.cs`, `AzureSearchSearcher.cs`, `IAzureSearchSearcher.cs`.

### 3. Constants

18.2.0 `Umbraco.Cms.Search.Core/Constants.cs` had `Constants.IndexAliases` and `Constants.FieldNames`. 19.0.0 `Umbraco.Core/Constants-Search.cs` has `Umbraco.Cms.Core.Constants.Search.IndexAliases` and `Umbraco.Cms.Core.Constants.Search.FieldNames`. The values did not change. The new class also has `IndexAliases.DraftElements` and `MemberFieldNames`.

The package has its own `UmbracoAzureSearch.Constants` namespace. Keep the fully qualified name `Umbraco.Cms.Core.Constants.Search...`.

### 4. AsKeyword

`AsKeyword(this Guid)` is now in `Umbraco.Core/Extensions/GuidExtensions.cs`, namespace `Umbraco.Cms.Core.Extensions`. Add that `using`.

### 5. IIndexer gets a cancellation token

Compare `Umbraco.Cms.Search.Core/Services/IIndexer.cs` (18.2.0) with `Umbraco.Core/Search/IIndexer.cs` (19.0.0). Each method has a new required last parameter:

```csharp
Task AddOrUpdateAsync(string indexAlias, Guid id, UmbracoObjectTypes objectType, IEnumerable<Variation> variations, IEnumerable<IndexField> fields, ContentProtection? protection, CancellationToken cancellationToken);
Task DeleteAsync(string indexAlias, IEnumerable<Guid> ids, CancellationToken cancellationToken);
Task ResetAsync(string indexAlias, CancellationToken cancellationToken);
Task<IndexMetadata> GetMetadataAsync(string indexAlias, CancellationToken cancellationToken);
```

Package impact:

- `AzureSearchIndexer` implements the four methods. Pass the token to the Azure SDK calls where it is safe.
- `ResetAsync` must stay a non-async method. `RebuildWrites` sets an `AsyncLocal` in it. A new parameter does not change that.
- The tests call these methods about 90 times through `IAzureSearchIndexer`. A call through the interface needs the token. Either pass `CancellationToken.None` in the tests or add an overload.

### 6. ISearcher gets a cancellation token

`Umbraco.Core/Search/ISearcher.cs` adds `CancellationToken cancellationToken = default` after `maxSuggestions`.

Package impact:

- The explicit implementation `ISearcher.SearchAsync` in `AzureSearchSearcher.cs` must add the parameter.
- `IAzureSearchSearcher.SearchAsync` (the overload with `queryType`, `searchMode` and scoring options) and `SuggestAsync` should also get a token. This is a public API change of the package. Version 19 is a new major, so it is acceptable.
- Overload resolution: a call on `IAzureSearchSearcher` still picks the derived overload, because C# drops base interface candidates when a derived candidate applies.

### 7. IIndexDocumentService gets a cancellation token

`Umbraco.Core/Search/Indexing/IIndexDocumentService.cs`: all five methods have a required token. The package calls `DeleteAllAsync()` in `AzureSearchIndexManager.ClearDocumentCacheAsync`. The test fake `DocumentCache` in `AzureSearchZeroDowntimeRebuildTests.cs` implements the interface.

### 8. The Examine provider is in every site

Facts:

- `Umbraco.Cms/Umbraco.Cms.csproj` references `Umbraco.Cms.Search.Provider.Examine`.
- `Umbraco.Cms.Search.Provider.Examine/DependencyInjection/ExamineSearchProviderComposer.cs` calls `AddSearchCore()` and `AddExamineSearchProvider()`.
- `Umbraco.Cms.Search.Provider.Examine/DependencyInjection/ServiceCollectionExtensions.cs` registers `IIndexer` and `ISearcher` as transient Examine types. It also configures `IndexOptions` for `Umb_Content`, `Umb_PublishedContent`, `Umb_Media`, `Umb_Members` and `Umb_Elements`.
- `IndexOptions.RegisterContentIndex` overwrites the registration for an alias (`Umbraco.Core/Search/Configuration/IndexOptions.cs`). The last `Configure<IndexOptions>` callback wins.
- `Umbraco.Cms.Api.Delivery/Services/DeliveryApiContentQueryProvider.cs` injects the plain `ISearcher`, not `ISearcherResolver`. The last `ISearcher` registration wins for Delivery API queries.
- Umbraco does not order composers without `[ComposeAfter]` or `[ComposeBefore]` (`Umbraco.Core/Composing/ComposerGraph.cs`). The docs say the same for the Examine composer in Umbraco 16: "any custom code registered the same way is not guaranteed to run after the core setup" (`version-specific.md`, "Examine is now registered via a composer").

Effect: the README tells users to call `AddUmbracoAzureSearch` in their own composer. If the Examine composer runs after it, Examine owns the four indexes and the default `ISearcher`. The package then does nothing, and no error shows.

In 18, this risk did not exist. The Examine provider was a separate package (`Umbraco.Cms.Search.Provider.Examine` 18.2.0), and an Azure site did not install it.

Fix options:

- The package ships a composer with `[ComposeAfter(typeof(ExamineSearchProviderComposer))]`. `ExamineSearchProviderComposer` is public and sealed.
- The README tells users to put that attribute on their composer.
- The package disables the Examine composer with `[Disable(typeof(ExamineSearchProviderComposer))]` (`Umbraco.Core/Composing/DisableAttribute.cs`). Then the package must also own `Umb_Elements` (see item 10), and the package must call `AddSearchCore` itself.

### 9. Examine rebuilds indexes it does not own

Facts from `Umbraco.Cms.Search.Provider.Examine/BackgroundJobs/IndexRebuildJob.cs` and `DependencyInjection/UmbracoBuilderExtensions.cs`:

- Examine always adds a Lucene index for each of the five aliases, whatever provider the alias is registered to.
- The job takes every content index registration from `IndexOptions`, not only the Examine ones.
- An alias is "missing" when its Lucene index exists in Examine but has no data on disk.
- Two minutes after start, the job calls `IContentIndexingService.Rebuild` for each missing alias. It runs on every server role.

Effect: an alias that the package owns never gets Lucene data. The job then rebuilds that alias after each start, and the rebuild goes to the Azure indexer. With zero-downtime rebuild on, each start also creates and swaps a new Azure index. On a subscriber, `ShouldNotManipulateIndexes` stops the writes, but the content walk still runs.

Verify this in an integration run before the fix. The code path is clear, but I did not run it.

Fix options: disable the Examine composer (item 8, third option), or remove the `IndexRebuildJob` hosted job registration in the package composer. The second option is fragile, because the job type is internal.

### 10. New Umb_Elements index

- `Constants.Search.IndexAliases.DraftElements = "Umb_Elements"` holds library elements (`UmbracoObjectTypes.Element`). Element containers are not indexed. Their keys go to `Umb_ParentId` and `Umb_PathIds` (`Umbraco.Cms.Search.Core/Services/ContentIndexing/Indexers/SystemFieldsContentIndexer.cs`).
- The backoffice element search uses this index (`Umbraco.Core/Services/IndexedEntitySearchService.cs`).
- The package registers four indexes. If Examine stays, `Umb_Elements` stays on Examine, and the site uses two providers.
- If the package owns `Umb_Elements`: register it in `ServiceCollectionExtensions.cs` and `EnsureIndicesNotificationHandler.cs`. Add it to `BackofficeIndexes` in `AzureSearchIndexOptionsValidator.cs`. Add the `Element` object type to `UmbracoContentSource.cs` for content scope and per-index indexers. Update the README ("four default indexes").

### 11. Umb_Name has keywords

`SystemFieldsContentIndexer` 19.0.0 writes `Umb_Name` as `new() { TextsR1 = [name], Keywords = [name] }`. In 18.2.0 it was `TextsR1` only.

Package impact:

- `DocumentMapper` already maps a field with several value types. It adds `Umb_Name_keywords` and a sortable copy. Existing Azure indexes get the new fields through the schema update on the first write. Old documents do not have the value until a rebuild.
- `IndexSchema.SystemFields` has the sample `TextsR1 = ["x"]` for `Umb_Name`. Add `Keywords`, so a new index has the field from the start.
- `AzureSearchIndexOptionsValidator.SystemFieldCount = 25` counts the system fields. It grows by the keyword field and its sortable copy.

### 12. Member fields and external members

- `MemberFieldsContentIndexer` is a new default `IContentIndexer` (`Umbraco.Cms.Search.Core/DependencyInjection/UmbracoBuilderExtensions.cs`). It writes `Umb_Email` and `Umb_UserName` as `TextsR2` and `Keywords`, and `Umb_IsApproved`, `Umb_IsLockedOut` and `Umb_IsExternalMember` as integers (`Services/ContentIndexing/Indexers/MemberIndexFields.cs`).
- The package treats every `Umb_` field as a system field (`IndexDefinition.IsSystemField`), so these fields are automatic and searchable. Member email addresses and user names go into Azure and into `allTexts`. State this in the docs.
- The `Umb_Members` field count in `AzureSearchIndexOptionsValidator` grows.
- `ExternalMemberIndexingService` writes external members to every index that holds `Member`. During a rebuild it writes in the `IndexRebuildingNotification` handler. `ContentIndexingService.RebuildAsync` publishes that notification after the change strategy returns and before `IndexRebuildCompletedNotification`. The `AsyncLocal` that `RebuildWrites.Begin` sets in `ResetAsync` stays inside the strategy's async method, so these writes are not rebuild writes. For a zero-downtime rebuild they likely go to both slots, not in the batch. Verify with a test.

### 13. NuGet references

- `Umbraco.Cms.Search.Core` 19.0.0 is on NuGet and still holds `AddSearchCore`, `ContentIndexingService` and the change strategies. The abstractions that the package implements are in `Umbraco.Cms.Core`.
- The 19.0.0 `Umbraco.Cms.Search.Core` depends only on `Umbraco.Cms.Infrastructure`. The 18.2.0 project also referenced `Umbraco.Cms.Api.Common`, `Umbraco.Cms.Api.Management` and `Umbraco.Cms.Web.Common`.
- The package references `Umbraco.Cms.Web.Website`, `Umbraco.Cms.Web.Common`, `Umbraco.Cms.Api.Common` and `Umbraco.Cms.Api.Management`. The package code uses only `Umbraco.Cms.Core` and `Umbraco.Extensions` namespaces from them. All four exist at 19.0.0. A smaller reference set is possible: `Umbraco.Cms.Search.Core` (for `AddSearchCore` and the change strategy types). Confirm with a build.

### 14. More callers of the searcher

In 18, the backoffice and the Delivery API used Umbraco Search only with the opt-in packages `Umbraco.Cms.Search.BackOffice` and `Umbraco.Cms.Search.DeliveryApi`. In 19, they always use it (docs, "Examine integration replaced by Umbraco Search").

Queries that now reach the Azure searcher:

- Backoffice child search (`Umbraco.Core/Services/ContentSearchServiceBase.cs`): `KeywordFilter` on `Umb_Id` and `Umb_ParentId`, `IntegerExactFilter` on `Umb_Level`, `TextSorter` on `Umb_Name`, `DateTimeOffsetSorter` on `Umb_UpdateDate`, `ScoreSorter`.
- Backoffice entity search (`Umbraco.Core/Services/IndexedEntitySearchService.cs`): `KeywordFilter` on `Umb_ContentTypeId` and `Umb_PathIds`.
- Delivery API (`Umbraco.Cms.Api.Delivery/Services/DeliveryApiContentQueryProvider.cs`): the same filter and sorter types as the 18.2.0 `Umbraco.Cms.Search.DeliveryApi`.
- `IPublishedContentQuery.Search` (`Umbraco.Cms.Search.Core/Services/SearchEnabledPublishedContentQuery.cs`): text query on `Umb_PublishedContent`, with the culture of the variation context for `"*"`.

The package supports all of these. Add integration tests for them.

### 15. Delivery API handler filter

The 19.0.0 `DeliveryApiContentIndexer` skips handlers that implement `ISystemContentIndexHandler`. The 18.2.0 version skipped handlers in the `Umbraco.Cms.Api.Delivery` namespace. All ten core handlers implement the interface and are in that namespace, so `ConfigureIndexHandlerFields` gives the same result. Change the check to `is not ISystemContentIndexHandler` to match the CMS.

### 16. Test project

- `Umbraco.Cms.Search.Provider.Examine` 18.2.0 goes to 19.0.0.
- `AzureSearchTestBase.cs` imports `Umbraco.Cms.Search.Provider.Examine.Configuration` but does not use it. Remove the line.
- `IndexDocument` moved to `Umbraco.Cms.Core.Search.Indexing`.

## No change needed

- Backoffice client: the package has no `App_Plugins` or `Client` assets. The renamed Search section aliases (`Umb.Workspace.SearchRoot`, `Umb.Workspace.SearchIndex`, docs `version-specific.md`) do not apply.
- Index aliases and system field names: same values, so existing Azure indexes keep their names.
- `IndexOptions`, `ContentIndexRegistration`, filter, facet and sorter models, `Document`, `SearchResult`, `IndexValue`, `IndexMetadata`, `HealthStatus`, `IContentIndexer`, `IContentIndexingService`, `IOriginProvider`: same members.
- Rebuild order in `ContentIndexingService`: still `IndexRebuildStartingNotification`, then `ResetAsync` and writes in the strategy, then `IndexRebuildCompletedNotification`. The new `IndexRebuildingNotification` comes before the completed notification.
- CMS APIs: `IContentService`, `IMediaService` and `IMemberService` still have `GetById(Guid)`, now from `IContentServiceBase<T>`. `IContentTypeBaseService.Get(string)`, `ILanguageService.GetAllAsync`, `IServerRoleAccessor`, `ServerRole.Subscriber`, the application lifetime notifications, `AddNotificationHandler`, `AddNotificationAsyncHandler`, `ContentIndexHandlerCollection`, `IContentIndexHandler.GetFields` and `FieldType` are unchanged.

## Open questions for the map

- Does the package let Examine stay (and use `[ComposeAfter]`), or disable Examine and own all five indexes? This decides items 8, 9 and 10.
- Confirm item 9 with a run on Umbraco 19.
- Confirm the external member write path in item 12 with a test.
