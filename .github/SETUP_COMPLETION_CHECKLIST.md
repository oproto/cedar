# CI/CD Setup Completion Checklist

This checklist tracks the completion status of all CI/CD pipeline setup tasks.

## Automated Setup (Completed via Code)

### ✅ Workflows Created
- [x] Build validation workflow (`build.yml`)
- [x] Test workflow with unit tests and Cedar validation (`test.yml`)
- [x] Release workflow (`release.yml`)
- [x] PR validation workflow (`pr-validation.yml`)
- [x] Failure notification workflow (`failure-notification.yml`)
- [x] Documentation validation workflow (`docs-validation.yml`)
- [x] Dependabot configuration for GitHub Actions (`dependabot.yml`)

### ✅ Documentation Created
- [x] CHANGELOG.md with Keep a Changelog format
- [x] CONTRIBUTING.md
- [x] Branch protection setup guide
- [x] Manual setup requirements document
- [x] GitHub workflows README

The workflows have not run on GitHub yet.

## Manual Setup Required

Nothing below is configured. See [MANUAL_SETUP_REQUIRED.md](./MANUAL_SETUP_REQUIRED.md) for the full list.

### ⏳ GitHub
- [ ] Actions and Dependabot enabled
- [ ] `ci-failure` and `dependencies` labels created
- [ ] Private vulnerability reporting enabled
- [ ] `production` environment created
- [ ] `NUGET_USER` repository variable set
- [ ] Decision made on whether a `develop` branch exists

### ⏳ NuGet.org
- [ ] Optional: package ID prefix reserved (by email to account@nuget.org, not needed to publish)
- [ ] Trusted Publishing policy created for `Oproto.Cedar`, `Oproto.Cedar.Merge` and `Oproto.Cedar.Merge.Tool` (repository `oproto/cedar`, workflow `release.yml`, environment `production`)

### ⏳ Branch Protection Rules

**Status**: Pending manual configuration by repository administrator

**Instructions**: See [BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md)

**Quick Link**: `https://github.com/oproto/cedar/settings/branches`

**Checklist**:
- [ ] `main` branch protection configured
  - [ ] Require pull request with 1 approval
  - [ ] Require all 8 status checks to pass
  - [ ] Require branches to be up to date
  - [ ] Require conversation resolution
  - [ ] Prevent force pushes
  - [ ] Prevent deletions
  - [ ] Include administrators in restrictions
- [ ] `develop` branch protection configured (only if the branch exists; same settings as `main`)
- [ ] Configuration tested with test PR
- [ ] Team notified of new protection rules

**Time Estimate**: 15-25 minutes

**Prerequisites**:
- Repository admin access
- All workflows have run at least once (so status checks appear)

## Optional Enhancements

### Recommended
- [ ] Add workflow status badges to README.md
  - [ ] Build status badge
  - [ ] Test status badge
  - [ ] NuGet version badge (after the first publish)

### Future Considerations
- [ ] Point the `cedar-validation` job at generated policies once the generator emits them
- [ ] Switch coverage collection back on and track it
- [ ] Add code signing for assemblies
- [ ] Add security scanning (for example GitHub Advanced Security)

## Verification Steps

Once branch protection is configured, verify the setup:

### 1. Test Direct Push Prevention

```bash
git checkout main
echo "test" >> README.md
git commit -am "test: direct push"
git push origin main
# Expected: Error - protected branch
```

### 2. Test PR Workflow

```bash
git checkout -b test/ci-verification
echo "test" >> README.md
git commit -am "test: verify CI/CD"
git push origin test/ci-verification
# Create PR via GitHub UI
# Verify: All checks run, approval required, cannot merge until checks pass
```

### 3. Test Release Workflow

Register the NuGet.org Trusted Publishing policies first. A tag push publishes packages to NuGet.org.

```bash
# On main branch with all changes merged
git tag v0.0.1-test.1
git push origin v0.0.1-test.1
# Verify: Release workflow runs, packages built, GitHub Release created
# Clean up: Delete test release and tag
```

### 4. Test Failure Notification

```bash
# Create a PR that breaks tests
# Merge to main
# Verify: Issue created automatically for workflow failure
# Fix the issue
# Verify: Issue closed automatically when workflow succeeds
```

## Completion Sign-Off

**Setup Completed By**: _________________  
**Date**: _________________  

**Verified By**: _________________  
**Date**: _________________  

**Notes**:

---

## Next Steps After Completion

1. **Communicate to Team**
   - Notify all contributors about new branch protection rules
   - Share CONTRIBUTING.md
   - Explain the PR process and required checks

2. **Monitor Initial Usage**
   - Watch first few PRs to ensure workflows work correctly
   - Gather feedback from contributors
   - Adjust settings if needed

3. **Plan First Release**
   - Review CHANGELOG.md
   - Plan version number (following semantic versioning)
   - Test release process with pre-release tag first
   - Document any issues for improvement

4. **Continuous Improvement**
   - Monitor workflow performance
   - Optimize caching and parallelization
   - Add additional checks as needed
   - Keep workflows and actions up to date

## Support and Resources

- **Branch Protection Setup**: [BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md)
- **Manual Setup Overview**: [MANUAL_SETUP_REQUIRED.md](./MANUAL_SETUP_REQUIRED.md)
- **Workflows Documentation**: [WORKFLOWS.md](./WORKFLOWS.md)
- **GitHub Documentation**: https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches

## Troubleshooting

If you encounter issues:
1. Review the troubleshooting section in BRANCH_PROTECTION_SETUP.md
2. Check workflow logs in GitHub Actions
3. Verify all prerequisites are met
4. Create an issue in the repository for assistance
