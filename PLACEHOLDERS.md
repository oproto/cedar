# Placeholders

Values in this repository that are placeholders or copied from another project and must be confirmed or replaced before the first release.

| Placeholder | File(s) | Replace with |
|-------------|---------|--------------|
| Docs domain `https://TODO-cedar-docs-domain.example` | `README.md`, `PACKAGE_README.md`, `docs/**`, `.kiro/steering/documentation.md` | The real documentation site URL |
| `PackageProjectUrl` in `Directory.Build.props` (set to `https://github.com/oproto/cedar`, the project link on nuget.org) | `Directory.Build.props` | The documentation site URL, once there is a domain |
| Package icon (solid-colour 128x128 PNG) | `docs/assets/icon.png` | The real icon |
| LICENSE copyright year (2025) | `LICENSE` | The correct year |
| Copyright string `Copyright © Oproto` (copied from FDDB) | `Directory.Build.props` | The intended copyright holder text |
| `vars.NUGET_USER` repository variable | `.github/workflows/release.yml` | A repository variable holding the NuGet.org user, set in GitHub |
| `production` GitHub environment | `.github/workflows/release.yml` | An environment of that name created in GitHub |
| Dependabot reviewers and assignees `oproto/maintainers` (copied from FDDB; the team may not exist) | `.github/dependabot.yml` | An existing team or user |
| Pinned `CEDAR_CLI_VERSION` (`4.15.0`) | `.github/workflows/test.yml` (`cedar-validation` job) | The Cedar CLI version to validate with, bumped deliberately. Also named in `.github/CI_CD_GUIDE.md` |
| Funding handles `dguisinger` and `buymeacoffee.com/danguisinger` (copied from FDDB, same maintainer) | `.github/FUNDING.yml`, `README.md` | Confirm they are right for this project |
| Required status-check names (`Build (<os>)`, `Unit Tests (<os>)`, `Cedar Validation`, `Validate PR`), derived from the workflow files and not yet seen on GitHub | `.github/BRANCH_PROTECTION_SETUP.md`, `.github/BRANCH_PROTECTION_QUICK_REFERENCE.md`, `.github/WORKFLOWS.md` | The names GitHub actually shows on the first pull request (called workflows are prefixed with the calling job name) |
| Repository `oproto/cedar`, which does not exist on GitHub yet | `.github/*.md`, `README.md`, `CONTRIBUTING.md` | Confirm the final owner and name |
| NuGet.org Trusted Publishing policies (the optional `Oproto.*` prefix reservation is requested by email and is not needed to publish) | `.github/MANUAL_SETUP_REQUIRED.md`, `.github/workflows/release.yml` | Policies created per package for repo `oproto/cedar`, workflow `release.yml`, environment `production` |
| `ci-failure`, `dependencies` and `github-actions` labels (do not exist yet) | `.github/workflows/failure-notification.yml`, `.github/dependabot.yml` | Labels created in the repository |
| Placeholder projects `Oproto.Cedar.Merge.Cdk` and `Oproto.Cedar.Merge.Lambda` (not packed, not published, no implementation) | `README.md` (Projects table), the two projects | A design and an implementation, then `IsPackable`, a `release.yml` pack step and a Trusted Publishing policy for the package |
| Docs domain placeholder excluded from link checks | `tools/docs-validate/README.md`, `tools/docs-validate/lychee.toml` | Remove the exclusion once the real domain exists |

## Open points
- The docs domain is not decided yet. The placeholder `https://TODO-cedar-docs-domain.example` stays in the documentation until it is. The package project URL does not use it: it points to the repository. The name "Cedar" is generic, and the maintainer has not chosen a domain.
- The package icon is deferred. `docs/assets/icon.png` is a solid-colour stand-in, and a real icon is not needed for an alpha.

- The NuGet badges in the README show the latest version including pre-releases (`nuget/vpre`). They display "package not found" until the first publish.
- No `CODE_OF_CONDUCT.md` exists. Neither reference repository has one.
- `compass.yml` from FDDB was not copied (it carries Atlassian identifiers).
- `.github/dependabot.yml` has no `target-branch` (FDDB targets `develop`). The cedar repository starts with `main` only, and Dependabot errors on a missing target branch. Create `develop` and set `target-branch`, or keep `main`.
- The workflows still list `develop`, `release/**` and `hotfix/**` in their branch filters, as FDDB does. This is harmless while those branches do not exist.
