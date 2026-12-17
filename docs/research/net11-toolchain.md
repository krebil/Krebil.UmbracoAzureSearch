# Research: the toolchain on net11.0

Issue: [#103](https://github.com/krebil/Krebil.UmbracoAzureSearch/issues/103). Map: [#101](https://github.com/krebil/Krebil.UmbracoAzureSearch/issues/101).
Base: `origin/main` at `e92f94b` (the 18 line). Date: 2026-12-17.

## Question

What must change for the package, the tests and CI to build and run on net11.0?

## Summary

- All runtime dependencies of the package can be used on net11.0 without a version change. No dependency has a net11.0 asset. NuGet picks the nearest older asset.
- The Umbraco 19 packages target net11.0 only. They force the package and the test project to net11.0.
- Do not move Azure.Search.Documents to `12.1.0` or `12.2.0-beta.1` as part of the port. Both remove `ServiceVersion.V2026_08_01_Preview`, which the serverless code uses. The build fails.
- CI must install the .NET 11 SDK on purpose. Today CI uses whatever SDK the runner image has. On 2026-12-15 that image already had SDK 11.0.100.
- One machine can build the 18 and 19 lines side by side if the .NET 11 SDK is installed. The .NET 11 SDK builds net10.0 and net11.0. A `global.json` per branch is not necessary, but it makes the SDK choice clear.
- The NuGet trusted publishing policy is tied to the workflow file name, not to a branch. A release from a 19 branch works if the file stays `release-nuget.yml`.
- No trial build was done. The .NET 11 SDK is not installed on this machine. The port task must confirm the findings with a real build.

## Findings

### 1. Umbraco 19 packages target net11.0 only

| Package | Version | Target frameworks | Source |
| --- | --- | --- | --- |
| Umbraco.Cms.Search.Core | 19.0.0 | net11.0 | nuspec [1] |
| Umbraco.Cms.Search.Provider.Examine | 19.0.0 | net11.0 | nuspec [1] |
| Umbraco.Cms.Web.Website | 19.0.0 | net11.0 | nuspec [1] |
| Umbraco.Cms.Api.Management | 19.0.0 | net11.0 | nuspec [1] |

- The Umbraco 19 dependencies use ranges `[19.0.0, 20.0.0)`.
- Umbraco CMS tag `release-19.0.0` sets `<TargetFramework>net11.0</TargetFramework>` in `Directory.Build.props` and SDK `11.0.100` with `rollForward: latestFeature` in `global.json` [2].
- In Umbraco 19, Umbraco Search lives in the CMS repo (`src/Umbraco.Cms.Search.Core`, `src/Umbraco.Cms.Search.Provider.Examine`). The NuGet package IDs do not change. Both IDs have a `19.0.0` release on nuget.org [1][2].

A net11.0 package cannot be referenced from a net10.0 project. So both projects must move to net11.0.

### 2. Runtime dependencies of the package

| Package | Version on main | Assets | net11.0 result | Source |
| --- | --- | --- | --- | --- |
| Azure.Search.Documents | 12.1.0-beta.2 | net10.0, net8.0, netstandard2.0 | Uses the net10.0 asset | nuspec [1] |
| Throw | 1.4.0 (latest) | net6.0 | Uses the net6.0 asset | nuspec [1] |

Neither package has a net11.0 asset. A net11.0 project can use a net10.0 or net6.0 asset. No change is necessary.

#### Azure.Search.Documents versions

Available versions on 2026-12-17 [1][3]:

| Version | Date | Note |
| --- | --- | --- |
| 12.1.0-beta.2 | 2026-08-27 | Used on main. Default service version `2026-08-01-preview`. |
| 12.1.0 | 2026-11-13 | GA. Default service version `2026-10-01`. |
| 12.2.0-beta.1 | 2026-11-20 | Default service version `2026-11-01-preview`. "Removed older preview service-version options." |

`AzureSearchClientFactory.CreateSearchIndexClient` uses `SearchClientOptions.ServiceVersion.V2026_08_01_Preview` when `IsServerless` is true. The comment says serverless services need the preview API version for paged list calls. Commit `cc43f43` added this.

The `ServiceVersion` enum in the SDK source [4]:

- Tag `Azure.Search.Documents_12.1.0`: the newest values are `V2026_04_01` and `V2026_10_01`. No preview values.
- Tag `Azure.Search.Documents_12.2.0-beta.1`: the newest values are `V2026_10_01` and `V2026_11_01_Preview`. No `V2026_08_01_Preview`.

Result: a change to either newer version breaks the build. Keep `12.1.0-beta.2` for the net11.0 port. A move to a newer version is a separate task. It must find which service version supports paged list calls on serverless.

### 3. Test project dependencies

| Package | Version on main | Latest on nuget.org | Version in Umbraco 19 tests [2] | Required for net11.0 |
| --- | --- | --- | --- | --- |
| Umbraco.Cms.Search.Provider.Examine | 18.2.0 | 19.0.0 | (project reference) | Yes. Change to 19.0.0. |
| Microsoft.NET.Test.Sdk | 17.8.0 | 18.13.0 | 18.11.1 | No. Recommended. |
| NUnit | 3.14.0 | 5.0.0 | 3.14.0 | No |
| NUnit3TestAdapter | 4.5.0 | 6.4.0 | 4.6.0 | No. Recommended. |
| NUnit.Analyzers | 3.9.0 | 4.16.0 | (not used) | No |
| coverlet.collector | 6.0.0 | 10.1.1 | (not used) | No |
| DotNetEnv | 3.1.1 | 3.2.0 | (not used) | No. netstandard2.0 asset [1]. |

- Umbraco 19 runs its own tests with NUnit 3.14.0, NUnit3TestAdapter 4.6.0 and Microsoft.NET.Test.Sdk 18.11.1 on net11.0 [2]. This shows that NUnit 3 works on net11.0.
- Keep NUnit 3. NUnit 4 and 5 have breaking changes (for example, classic asserts move to a separate namespace). That work is not part of the port.
- Microsoft.NET.Test.Sdk 17.8.0 is from 2023. It is expected to run on net11.0, but this is not tested. Use the Umbraco 19 versions to remove the risk.

### 4. GitHub Actions

Facts:

- Both workflows call `actions/setup-dotnet@v4` with no `dotnet-version` and no `global-json-file`.
- With no version input, setup-dotnet uses the latest SDK on the runner. "Unless a concrete version is specified in the global.json file, the latest .NET version installed on the runner (including preinstalled versions) will be used by default." [5]
- The repo has no `global.json`.
- `ubuntu-latest` is Ubuntu 26.04 [6]. The test run on 2026-12-15 (run 49559525524) used image `ubuntu-26.04`, version `20261129.15.1`.
- The Ubuntu 26.04 and 24.04 images list .NET SDK `11.0.100` as preinstalled [6].
- The latest setup-dotnet release is `v6.1.0` (2026-11-03). v6.0.0 moved the action to ESM and upgraded dependencies [7].

Inference: CI on main already builds net10.0 with SDK 11.0.100. This is not by design. It depends on the runner image.

Required: install the SDK on purpose. Two options:

| Option | Change | Effect |
| --- | --- | --- |
| A. `dotnet-version` input | `dotnet-version: '11.0.x'` in each workflow | Simple. The version lives in two workflow files. |
| B. `global.json` | Add `global.json`. Set `global-json-file: global.json` in each workflow | One source of truth for CI and local builds. Same as Umbraco CMS. |

Recommendation: option B. It also answers question 5.

Also update `actions/setup-dotnet@v4` to `@v6`. This is not required for net11.0.

`tests.yml` runs on `push` to `main` and `v17` only. Add the 19 branch (or the 18 branch, if `main` becomes 19) to `branches`. This depends on the branch decision on the map.

### 5. Build the 18 and 19 lines on one machine

- The .NET 10 SDK cannot build net11.0. It fails with NETSDK1045: "The current .NET SDK does not support 'newer version' as a target." [8]
- The .NET 11 SDK can build net10.0 and net11.0. An SDK builds its own target framework and all older ones. CI on main already does this (section 4).
- With no `global.json`, `dotnet` uses the highest installed SDK [9].
- `dotnet` finds `global.json` by a search from the current directory up through the parent directories [9]. Each branch or worktree can have its own file.

Result: install the .NET 11 SDK. Then both lines build. A `global.json` is not necessary for this.

A `global.json` per branch is still useful:

- 18 line: `"version": "10.0.100", "rollForward": "latestMajor"`. This accepts SDK 10 and 11. It does not block a machine that has only SDK 10.
- 19 line: `"version": "11.0.100", "rollForward": "latestFeature"`, the same as Umbraco CMS [2]. A machine with only SDK 10 gets a clear SDK error, not NETSDK1045.

Do not use `"rollForward": "latestFeature"` with `10.0.100` on the 18 line. Then the 18 line needs SDK 10, and a machine with only SDK 11 fails [9].

This machine has SDK 8.0.407, 9.0.102, 9.0.309 and 10.0.403. It cannot build net11.0 today.

### 6. NuGet trusted publishing

The GitHub Actions policy has these fields [10]:

- Repository Owner
- Repository
- Workflow File: "Enter the file name only (`build.yml`), do not include the `.github/workflows/` path."
- Environment (optional)

The policy has no branch field. A ref claim exists only for GitLab ("Must be a branch name"), and it is optional [10].

For a `release` event, GitHub runs the workflow from the tagged commit (`GITHUB_SHA` is "Last commit in the tagged release") [11]. A release whose tag is on a 19 branch runs `release-nuget.yml` from that branch.

Result: the current policy works for releases from any branch if the file name stays `release-nuget.yml`. Do not rename the file. If the 19 line needs a different workflow file, add a second policy for it.

## Required changes per file (19 line)

| File | Change | Required |
| --- | --- | --- |
| `src/UmbracoAzureSearch/UmbracoAzureSearch.csproj` | `TargetFramework` `net10.0` to `net11.0` | Yes |
| `src/UmbracoAzureSearch/UmbracoAzureSearch.csproj` | The five `Umbraco.Cms.*` ranges `[18.0.0,19.0.0)` to `[19.0.0,20.0.0)` | Yes |
| `src/UmbracoAzureSearch/UmbracoAzureSearch.csproj` | Keep `Azure.Search.Documents` `12.1.0-beta.2` and `Throw` `1.4.0` | No change |
| `src/UmbracoAzureSearch.Tests/UmbracoAzureSearch.Tests.csproj` | `TargetFramework` `net10.0` to `net11.0` | Yes |
| `src/UmbracoAzureSearch.Tests/UmbracoAzureSearch.Tests.csproj` | `Umbraco.Cms.Search.Provider.Examine` `18.2.0` to `19.0.0` | Yes |
| `src/UmbracoAzureSearch.Tests/UmbracoAzureSearch.Tests.csproj` | `Microsoft.NET.Test.Sdk` to `18.11.1`, `NUnit3TestAdapter` to `4.6.0` | Recommended |
| `global.json` (new) | `{"sdk": {"version": "11.0.100", "rollForward": "latestFeature", "allowPrerelease": false}}` | Recommended (needed for option B) |
| `.github/workflows/tests.yml` | `setup-dotnet` with `global-json-file: global.json` (or `dotnet-version: '11.0.x'`) | Yes |
| `.github/workflows/tests.yml` | Add the 19 branch to `push.branches` | Yes, after the branch decision |
| `.github/workflows/tests.yml` | `actions/setup-dotnet@v4` to `@v6` | Recommended |
| `.github/workflows/release-nuget.yml` | `setup-dotnet` with `global-json-file: global.json` (or `dotnet-version: '11.0.x'`) | Yes |
| `.github/workflows/release-nuget.yml` | Keep the file name. Trusted publishing matches it. | No change |
| `.github/workflows/release-nuget.yml` | `actions/setup-dotnet@v4` to `@v6` | Recommended |

Changes for the 18 and 17 lines (recommended, not required):

| File | Change |
| --- | --- |
| `global.json` (new) | `{"sdk": {"version": "10.0.100", "rollForward": "latestMajor"}}` on 18 and on 17. Both lines target net10.0. |
| `.github/workflows/tests.yml`, `release-nuget.yml` | `global-json-file: global.json`, so the SDK no longer depends on the runner image |

Package code changes for the Umbraco 19 API are not part of this research. See the breaking changes research on map #101.

## Open items

- Confirm all findings with a real `dotnet build` and `dotnet test` on SDK 11. No trial build was done here.
- Find the service version for serverless paged list calls before any Azure.Search.Documents upgrade.

## Sources

1. nuget.org flat container API, `index.json` and `.nuspec` per package and version. For example `https://api.nuget.org/v3-flatcontainer/azure.search.documents/12.1.0/azure.search.documents.nuspec`. Read 2026-12-17.
2. Umbraco CMS, tag `release-19.0.0` (`06aa5d9c15f`): `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `tests/Directory.Packages.props`, `src/Umbraco.Cms.Search.Core/*.csproj`, `src/Umbraco.Cms.Search.Provider.Examine/*.csproj`.
3. Azure SDK for .NET, `sdk/search/Azure.Search.Documents/CHANGELOG.md`: https://github.com/Azure/azure-sdk-for-net/blob/main/sdk/search/Azure.Search.Documents/CHANGELOG.md
4. Azure SDK for .NET, `sdk/search/Azure.Search.Documents/src/SearchClientOptions.cs` at tags `Azure.Search.Documents_12.1.0` and `Azure.Search.Documents_12.2.0-beta.1`.
5. actions/setup-dotnet README: https://github.com/actions/setup-dotnet/blob/main/README.md
6. actions/runner-images: `README.md`, `images/ubuntu/Ubuntu2604-Readme.md` (2026-12-07), `images/ubuntu/Ubuntu2404-Readme.md` (2026-12-04).
7. actions/setup-dotnet releases: https://github.com/actions/setup-dotnet/releases
8. NETSDK1045: https://learn.microsoft.com/en-us/dotnet/core/tools/sdk-errors/netsdk1045
9. global.json overview: https://learn.microsoft.com/en-us/dotnet/core/tools/global-json
10. NuGet Trusted Publishing: https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing
11. Events that trigger workflows, `release`: https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows
