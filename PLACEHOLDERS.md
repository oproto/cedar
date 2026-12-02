# Placeholders

Values in this repository that are placeholders or copied from another project and must be confirmed or replaced before the first release.

| Placeholder | File(s) | Replace with |
|-------------|---------|--------------|
| Docs domain `https://TODO-cedar-docs-domain.example` | `README.md`, `PACKAGE_README.md`, `docs/**`, `.kiro/steering/documentation.md`, `Directory.Build.props` (`PackageProjectUrl`) | The real documentation site URL |
| Package icon (solid-colour 128x128 PNG) | `docs/assets/icon.png` | The real icon |
| `security@oproto.com` (unconfirmed address) | `SECURITY.md` | A confirmed security contact, or remove the email route |
| Tool command name `cedar-merge` (provisional) | `Oproto.Cedar.Merge.Tool/Oproto.Cedar.Merge.Tool.csproj` (`ToolCommandName`) | The final command name |
| LICENSE copyright year (2025) | `LICENSE` | The correct year |
| Copyright string `Copyright © Oproto` (copied from FDDB) | `Directory.Build.props` | The intended copyright holder text |
| `vars.NUGET_USER` repository variable | `.github/workflows/release.yml` | A repository variable holding the NuGet.org user, set in GitHub |
| `production` GitHub environment | `.github/workflows/release.yml` | An environment of that name created in GitHub |
| Dependabot reviewers and assignees `oproto/maintainers` (copied from FDDB; the team may not exist) | `.github/dependabot.yml` | An existing team or user |
| Pinned `CEDAR_CLI_VERSION` (`4.15.0`) | `.github/workflows/test.yml` (`cedar-validation` job) | The Cedar CLI version to validate with, bumped deliberately. Also named in `.github/CI_CD_GUIDE.md` |
| Funding handles `dguisinger` and `buymeacoffee.com/danguisinger` (copied from FDDB, same maintainer) | `.github/FUNDING.yml`, `README.md` | Confirm they are right for this project |
| Required status-check names (`Build (<os>)`, `Unit Tests (<os>)`, `Cedar Validation`, `Validate PR`), derived from the workflow files and not yet seen on GitHub | `.github/BRANCH_PROTECTION_SETUP.md`, `.github/BRANCH_PROTECTION_QUICK_REFERENCE.md`, `.github/WORKFLOWS.md` | The names GitHub actually shows on the first pull request (called workflows are prefixed with the calling job name) |
| Repository `oproto/cedar`, which does not exist on GitHub yet | `.github/*.md`, `README.md`, `CONTRIBUTING.md` | Confirm the final owner and name |
| NuGet.org Trusted Publishing policies and the `Oproto.Cedar` prefix reservation (nothing is configured) | `.github/MANUAL_SETUP_REQUIRED.md`, `.github/workflows/release.yml` | Policies created per package for repo `oproto/cedar`, workflow `release.yml`, environment `production` |
| `ci-failure`, `dependencies` and `github-actions` labels (do not exist yet) | `.github/workflows/failure-notification.yml`, `.github/dependabot.yml` | Labels created in the repository |
| Placeholder steering files, to be written once the design settles | `.kiro/steering/cedar.md`, `.kiro/steering/entity-patterns.md` | The real API reference and entity patterns |
| Project descriptions marked "Placeholder." | `README.md` (Projects table) | Real descriptions once each project has a design |
| Docs domain placeholder excluded from link checks | `tools/docs-validate/README.md`, `tools/docs-validate/lychee.toml` | Remove the exclusion once the real domain exists |

## Open points

- NuGet badges are not in the README because nothing is published. Add them after the first publish.
- No `CODE_OF_CONDUCT.md` exists. Neither reference repository has one.
- `compass.yml` from FDDB was not copied (it carries Atlassian identifiers).
- Whether `Oproto.Cedar.Build` is bundled into the `Oproto.Cedar` package is undecided. It is not today.
- `.github/dependabot.yml` has no `target-branch` (FDDB targets `develop`). The cedar repository starts with `main` only, and Dependabot errors on a missing target branch. Create `develop` and set `target-branch`, or keep `main`.
- The workflows still list `develop`, `release/**` and `hotfix/**` in their branch filters, as FDDB does. This is harmless while those branches do not exist.
