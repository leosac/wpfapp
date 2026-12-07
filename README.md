# WpfApp [![Build Status](https://github.com/leosac/wpfapp/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/leosac/wpfapp/actions/workflows/build.yml) [![Codacy Badge](https://app.codacy.com/project/badge/Grade/5cdb66981df544b1b798cd54de5d33d8)](https://app.codacy.com/gh/leosac/wpfapp/dashboard?utm_source=gh&utm_medium=referral&utm_content=&utm_campaign=Badge_grade)

WPF UI library for Leosac branded desktop application.

## Shared test settings

`WpfApp.Tests` uses [Leosac.Tests](https://github.com/leosac/mstest) for shared VSTest/Coverlet settings locally and in CI. To collect coverage locally, run `dotnet test WpfApp.sln --collect "XPlat Code Coverage"`. The shared settings generate Cobertura and OpenCover reports and exclude generated code; they do not restrict coverage to the WpfApp assembly.

## Release promotion

Build and release settings are shared through `.github/workflow-config.json`. This library publishes its NuGet package; the demo is not packaged as a release deliverable. Tag builds archive NuGet packages and publish to GitHub Packages. After a successful tag build, promotion starts automatically; approve the `publish` deployment to publish to nuget.org. For an older eligible build or a GitHub prerelease, use **Actions > Promote release > Run workflow** on the default branch, providing the tag and successful Build run ID. The build must include the shared workflow's provenance artifacts; older or expired builds cannot be promoted.

Configure the repository's `publish` environment with required reviewers and the repository variable `NUGET_USER` (nuget.org username, not email). On nuget.org, create a Trusted Publishing policy for owner `leosac`, repository `wpfapp`, workflow `promote.yml` and environment `publish`, scoped to the intended packages. OIDC obtains a temporary publishing key; no stored `NUGET_API_KEY` secret is needed. Promotion reports direct/transitive dependency vulnerabilities and audit errors without blocking publication, validates the original packages (blocking on invalid packages), then publishes them without rebuilding and creates a GitHub Release with generated notes, packages and security reports. The shared workflow must be pushed before the caller can run. See the [shared workflows documentation](https://github.com/leosac/github-actions#manual-release-promotion) for setup, limitations and recovery after partial publication.

## License

The source code of this library is distributed under the **LGPLv3** license.

