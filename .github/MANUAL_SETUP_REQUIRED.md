# Manual Setup Required

This document lists configuration steps that cannot be automated and must be performed by hand on GitHub and NuGet.org.

**Nothing is configured yet.** No GitHub repository settings, branch protection, environments, variables or NuGet.org policies exist for this project. Until they do, the release workflow cannot publish.

Values that must be confirmed before the first release are listed in [PLACEHOLDERS.md](../PLACEHOLDERS.md).

## 1. GitHub repository settings

Repository: `https://github.com/oproto/cedar`

- [ ] Enable GitHub Actions for the repository (Settings → Actions → General).
- [ ] Enable Dependabot version updates (Settings → Code security). `dependabot.yml` only enables GitHub Actions updates. NuGet updates are switched off on purpose.
- [ ] Create the labels the workflows and Dependabot use: `ci-failure` (used by `failure-notification.yml`) and `dependencies` (used by `dependabot.yml`; Dependabot also uses `github-actions`).
- [ ] Make sure the team or user `oproto/maintainers` named in `dependabot.yml` exists, or change the reviewers and assignees.
- [ ] Decide whether a `develop` branch exists. The repository starts with `main` only. The workflows also list `develop`, `release/**` and `hotfix/**`, which is harmless when they do not exist. If `develop` is created, add it to the Dependabot configuration as `target-branch` and protect it like `main`.

## 2. Branch protection

**Status**: ⏳ Pending manual configuration

Detailed instructions are in [BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md). Quick link: `https://github.com/oproto/cedar/settings/branches`

1. **Configure `main` branch protection.**
   - Follow the checklist in BRANCH_PROTECTION_SETUP.md.
   - Add all 8 status checks. Workflows must have run once before the names appear in the list.
2. **Configure `develop` branch protection** only if the branch is created. Apply the same settings as `main`.
3. **Verify the configuration.**
   - Test direct push prevention.
   - Test the PR workflow.
   - Verify status checks are enforced.

Time estimate: 15-25 minutes. Prerequisites: admin access, and the workflows have run at least once.

GitHub branch protection cannot be set from workflows or git commands, and scripting it needs a token with admin scope. Manual setup is the simplest option for this project.

## 3. The `production` environment

`release.yml` runs the `publish-nuget` job in an environment named `production`.

- [ ] Create the environment (Settings → Environments → New environment → `production`).
- [ ] Optionally add required reviewers, so that a person approves each publish.
- [ ] Optionally restrict the environment to the `v*.*.*` tags.

The NuGet.org trusted publishing policies below name this environment. The names must match exactly.

## 4. Repository variable `NUGET_USER`

- [ ] Create a repository variable `NUGET_USER` (Settings → Secrets and variables → Actions → Variables) holding the NuGet.org user name that owns the packages.

`release.yml` passes it as `user: ${{ vars.NUGET_USER }}` to `NuGet/login@v1`. It is a variable, not a secret. No API key is stored in GitHub: the workflow exchanges its OIDC token for a short-lived key.

## 5. NuGet.org account

- [ ] Create or sign in to the NuGet.org account that will own the packages.
- [ ] Reserve the `Oproto.Cedar` package ID prefix (request a reserved prefix on nuget.org), so that other publishers cannot take IDs under it.
- [ ] For each package, create a Trusted Publishing policy (nuget.org → account menu → Trusted Publishing) with these values:

  | Field | Value |
  |-------|-------|
  | Repository owner | `oproto` |
  | Repository | `cedar` |
  | Workflow file | `release.yml` |
  | Environment | `production` |

  The packages are `Oproto.Cedar`, `Oproto.Cedar.Merge`, `Oproto.Cedar.Merge.Tool` and `Oproto.Cedar.Merge.Cdk`.
- [ ] Register the policy before the first tag is pushed. The first publish of a package ID may need the policy to exist already, because the ID does not exist on nuget.org until then.

## Prerequisites for the checks above

- ✅ The workflow files are in `.github/workflows` (`build.yml`, `test.yml`, `pr-validation.yml`, `release.yml`, `docs-validation.yml`, `failure-notification.yml`).
- ⏳ Workflows must have run at least once, so that status checks appear.
- ⏳ You need admin access to the repository and to the NuGet.org account.

## Completion Tracking

- [ ] GitHub Actions and Dependabot enabled
- [ ] `ci-failure` and `dependencies` labels created
- [ ] `main` branch protection configured
- [ ] `develop` decision made (and branch protection configured if it exists)
- [ ] `production` environment created
- [ ] `NUGET_USER` variable set
- [ ] `Oproto.Cedar` prefix reserved on NuGet.org
- [ ] Trusted Publishing policy created for each of the four packages
- [ ] Configuration verified with a test PR
- [ ] Date completed: __________
- [ ] Configured by: __________

## Support

If you encounter issues during setup:
1. Review the troubleshooting section in BRANCH_PROTECTION_SETUP.md
2. Check GitHub's and NuGet's official documentation
3. Create an issue in the repository for assistance

## Related Documentation

- [BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md) - Detailed setup instructions
- [GitHub Branch Protection Docs](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches)
- [NuGet Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)
