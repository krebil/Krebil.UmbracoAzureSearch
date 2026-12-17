# Umbraco 19: how Search and its default provider are registered

Research for issue #105 on map #101 ("Support Umbraco 19").

Question: how does a third-party provider such as this package take over the Umbraco Search indexes in Umbraco 19?

## Sources

- Umbraco CMS source at tag `release-19.0.0` (commit `06aa5d9c`). Links below point at that tag on GitHub. `U` = `https://github.com/umbraco/Umbraco-CMS/blob/release-19.0.0`.
- This package at `origin/main` (18 line).
- The Umbraco docs "version specific upgrades" page does not cover 19 yet (checked 2026-12-17). No official 19 docs on search providers were found. All findings below come from the source code.

## Short answer

1. Umbraco Search is on by default in Umbraco 19. The legacy Examine stack is removed. Backoffice search, the Delivery API and `IPublishedContentQuery` all run on Umbraco Search.
2. The Examine provider ships in the `Umbraco.Cms` metapackage. Its composer runs on every default site. It registers five indexes: `Umb_Content`, `Umb_PublishedContent`, `Umb_Media`, `Umb_Members` and the new `Umb_Elements`.
3. There is no dedicated extension point to replace the provider. A package takes over an index the same way as in 18: it calls `IndexOptions.RegisterContentIndex` for the alias. The last registration for an alias wins. The difference from 18 is that a second provider is now always present, so registration order matters.
4. The Examine provider still registers its Lucene indexes and its startup rebuild job when Azure owns the aliases. No setting turns this off. The only way to remove it is `[assembly: DisableComposer(typeof(ExamineSearchProviderComposer))]`.

## Registration flow in Umbraco 19

### Composers

| Composer | Assembly | Does |
| --- | --- | --- |
| `SearchCoreComposer` | `Umbraco.Cms.Search.Core` | Calls `AddSearchCore()` |
| `ExamineSearchProviderComposer` | `Umbraco.Cms.Search.Provider.Examine` | Calls `AddSearchCore()` and `AddExamineSearchProvider()` |

- `SearchCoreComposer`: `U/src/Umbraco.Cms.Search.Core/DependencyInjection/SearchCoreComposer.cs`.
- `ExamineSearchProviderComposer`: `U/src/Umbraco.Cms.Search.Provider.Examine/DependencyInjection/ExamineSearchProviderComposer.cs`.
- `AddSearchCore()` and `AddExamineSearchProvider()` are idempotent. Each adds a marker service and returns early on a second call.
- `AddDeliveryApi()` also calls `AddSearchCore()` and adds `DeliveryApiContentIndexer` (`U/src/Umbraco.Cms.Api.Delivery/DependencyInjection/UmbracoBuilderExtensions.cs#L70-L73`).

### Packages

- `Umbraco.Cms` (the metapackage) references `Umbraco.Cms.Search.Provider.Examine` (`U/src/Umbraco.Cms/Umbraco.Cms.csproj#L11`). A site that installs `Umbraco.Cms` gets the Examine provider and its composer.
- `Umbraco.Cms.Api.Delivery` references `Umbraco.Cms.Search.Core`.

### What `AddSearchCore()` registers

From `U/src/Umbraco.Cms.Search.Core/DependencyInjection/UmbracoBuilderExtensions.cs`:

- Indexing: `IContentIndexingService`, `ISearcherResolver`, `IIndexerResolver`, the content indexers, the change strategies and the notification handlers.
- `IPublishedContentQuery` is replaced with `SearchEnabledPublishedContentQuery`.
- `IContentSearchService`, `IMediaSearchService` and `IIndexedEntitySearchService` (backoffice search) are replaced with the Search versions.
- It registers no index and no `ISearcher` or `IIndexer`. A provider must do that.

### What `AddExamineSearchProvider()` registers

From `U/src/Umbraco.Cms.Search.Provider.Examine/DependencyInjection/UmbracoBuilderExtensions.cs` and `.../ServiceCollectionExtensions.cs`:

- Five Lucene indexes in Examine, one per alias (`UmbracoBuilderExtensions.cs#L74-L78`). With `Umbraco:CMS:Search:Examine:ZeroDowntimeIndexing` on, it registers an A and B copy of each instead (`#L58-L70`).
- `IndexRebuildJob`, a recurring background job (`#L103`).
- `ZeroDowntimeRebuildNotificationHandler`, only when `ZeroDowntimeIndexing` is on (`#L69-L70`).
- Default `IIndexer` and `ISearcher` as transient Examine implementations (`ServiceCollectionExtensions.cs#L37-L38`).
- Five index registrations through `services.Configure<IndexOptions>` (`ServiceCollectionExtensions.cs#L44-L51`):

| Alias | Constant | Object type | Change strategy |
| --- | --- | --- | --- |
| `Umb_Content` | `IndexAliases.DraftContent` | Document | Draft |
| `Umb_PublishedContent` | `IndexAliases.PublishedContent` | Document | Published |
| `Umb_Media` | `IndexAliases.DraftMedia` | Media | Draft |
| `Umb_Members` | `IndexAliases.DraftMembers` | Member | Draft |
| `Umb_Elements` | `IndexAliases.DraftElements` | Element | Draft |

The alias constants moved to `Umbraco.Cms.Core.Constants.Search.IndexAliases` (`U/src/Umbraco.Core/Constants-Search.cs`). `Umb_Elements` is new in 19. It powers backoffice search for library elements (`U/src/Umbraco.Core/Services/IndexedEntitySearchService.cs#L89-L94`).

### Who reads which index

| Consumer | How it gets the searcher | Index |
| --- | --- | --- |
| Backoffice search (`ContentSearchServiceBase`, `IndexedEntitySearchService`) | `ISearcherResolver` by alias | `Umb_Content`, `Umb_Media`, `Umb_Members`, `Umb_Elements` |
| `IPublishedContentQuery` (`SearchEnabledPublishedContentQuery`) | `ISearcherResolver` by alias | `Umb_PublishedContent` by default |
| Delivery API (`DeliveryApiContentQueryProvider`) | The default `ISearcher` from DI, not the resolver | `Umb_PublishedContent`, or `Umb_Content` for preview |

Source for the Delivery API row: `U/src/Umbraco.Cms.Api.Delivery/Services/DeliveryApiContentQueryProvider.cs#L47` and `#L114-L116`.

## How a provider takes over an index

### Index registration

`IndexOptions` keeps a dictionary keyed by alias. `RegisterContentIndex` overwrites the entry (`U/src/Umbraco.Core/Search/Configuration/IndexOptions.cs#L62`). The last `Configure<IndexOptions>` delegate to run wins. `ISearcherResolver` and `IIndexerResolver` then resolve the provider's types for that alias.

This works per alias. A provider can take one index, some, or all of them.

### Order between composers

`ComposerGraph` sorts composers only by `[ComposeAfter]` and `[ComposeBefore]` (`U/src/Umbraco.Core/Composing/ComposerGraph.cs`). Without these attributes the order follows type discovery and is not specified. A site composer that calls `AddUmbracoAzureSearch` can run before or after `ExamineSearchProviderComposer`.

Two registrations depend on this order:

| Registration | Effect when Examine runs last |
| --- | --- |
| `Configure<IndexOptions>` | Examine registrations overwrite the Azure registrations. All indexes go to Lucene. |
| Default `ISearcher` | The Delivery API queries Lucene, which is empty for aliases that Azure owns. |

Ways to make the order safe:

- Put `[ComposeAfter(typeof(ExamineSearchProviderComposer), Weak = true)]` on the composer that calls `AddUmbracoAzureSearch`. `Weak = true` stops a startup failure on sites without the Examine provider.
- Register the indexes with `IPostConfigureOptions<IndexOptions>`. Post-configure runs after all `Configure` delegates, so it wins for index registration in any composer order. It does not fix the default `ISearcher`.

### Turning off the Examine provider

- No configuration setting turns the Examine provider off. `ExamineSearchProviderSettings` has only `ZeroDowntimeIndexing` and `LuceneDirectoryFactory`.
- `[assembly: DisableComposer(typeof(ExamineSearchProviderComposer))]` removes the composer. `TypeLoader.GetAssemblyAttributes` reads this attribute from every scanned assembly, so a site or a package can declare it (`U/src/Umbraco.Core/DependencyInjection/UmbracoBuilder.Composers.cs`).
- Effects of the disable: no Lucene indexes, no `IndexRebuildJob`, no Examine Management API, no default `ISearcher` from Examine, and no registration for `Umb_Elements`. `SearchCoreComposer` still runs, so the core stays registered. `IExamineManager` falls back to the core `NoopExamineManager` (comment at `ServiceCollectionExtensions.cs#L27-L28`).
- After a disable, the provider must register `Umb_Elements`, or element search in the backoffice has no searcher.

## Side effects when Azure owns the default aliases and Examine stays on

### Lucene indexes stay registered

`AddExamineSearchProvider` registers the Lucene indexes without a check against `IndexOptions`. Content indexing uses the registered indexer, so nothing writes to these Lucene indexes. Whether Lucene creates empty index folders at startup is not verified.

### Startup rebuild of Azure indexes (inferred, verify)

`IndexRebuildJob` (`U/src/Umbraco.Cms.Search.Provider.Examine/BackgroundJobs/IndexRebuildJob.cs`):

1. At construction, it takes every content index registration from `IndexOptions`.
2. It keeps an alias when Examine has a Lucene index with that name and the Lucene index does not exist on disk (`#L61`, `#L117-L119`).
3. Two minutes after start (`#L69`), it calls `IContentIndexingService.Rebuild` for each kept alias (`#L106`). It runs on every server role.

`Rebuild` uses the registered indexer, which is Azure. Nothing creates the Lucene index, so the check is true again on the next start.

Inferred result: every application start, on every server, queues a full rebuild of the Azure indexes. This happens even when the site does not call `RebuildIndicesOnStartup`. An integration test against Umbraco 19 must confirm this.

### Examine zero-downtime handler

With `ZeroDowntimeIndexing` on, `ZeroDowntimeRebuildNotificationHandler` handles `IndexRebuildStartingNotification` and `IndexRebuildCompletedNotification` for every alias. It does not check which provider owns the alias. For an Azure alias it checks an empty Lucene shadow index, logs a warning and cancels its own swap. It does not touch Azure, but sites should keep this setting off when Azure owns the indexes.

## Umbraco 18 compared with 19

| Topic | 18 (`origin/main`) | 19 |
| --- | --- | --- |
| Umbraco Search | Separate NuGet package `Umbraco.Cms.Search.Core` | Part of the CMS. `SearchCoreComposer` runs by default |
| Examine provider | Separate package. Not installed unless the site adds it | In `Umbraco.Cms`. Its composer always runs |
| Default indexes | Four | Five (`Umb_Elements` added) |
| Alias constants | `Umbraco.Cms.Search.Core.Constants.IndexAliases` | `Umbraco.Cms.Core.Constants.Search.IndexAliases` |
| Provider contracts | `Umbraco.Cms.Search.Core.*` namespaces | `ISearcher`, `IIndexer`, `IndexOptions` moved to `Umbraco.Cms.Core.Search.*` |
| Site composer | Must call `AddSearchCore()` | `AddSearchCore()` is not needed. It is harmless |
| Competing registrations | None on a site without the Examine package | Examine registers the same aliases and the default `ISearcher` |
| Startup rebuild | Opt-in through `RebuildIndicesOnStartup` | Examine `IndexRebuildJob` can trigger it (see above) |

Contract and namespace changes are in scope for #102. They are listed here only because they touch registration.

## What the package must do differently from 18

1. Win the registration order against Examine. Ship a composer in the package with `[ComposeAfter(typeof(ExamineSearchProviderComposer), Weak = true)]`, or tell sites to put this attribute on their own composer. Also consider index registration through `IPostConfigureOptions<IndexOptions>`.
2. Keep the package `ISearcher` as the last default `ISearcher` registration. The Delivery API resolves the default `ISearcher`, not the resolver.
3. Decide what to do with `Umb_Elements`. Option A: leave it on Examine (mixed providers, Lucene stays on disk for elements). Option B: register it against Azure with `UmbracoObjectTypes.Element` and add it to `EnsureIndicesNotificationHandler`, the options validator and the rebuild handler.
4. Decide whether to disable the Examine composer. Disabling stops the Lucene indexes and the startup rebuild loop, but then the package must own all five aliases. Choose between a package-level `DisableComposer` (a strong default for all users) and a documented opt-in for sites.
5. Confirm the startup rebuild loop with an integration test on Umbraco 19. If it is real and Examine stays on, document it or prevent it.
6. Drop `builder.AddSearchCore()` from the README registration sample. It is now registered by default.
7. Use the new alias constants and the new contract namespaces (see #102).

## Open questions

- Does Lucene create index folders on disk for indexes that no code writes to? Not verified.
- Does `IndexRebuildJob` really rebuild Azure indexes on every start? Inferred from code only.
- Should the package disable Examine by default, or leave the choice to the site? This is a design decision for the port.
