# Branch Protection Quick Reference Card

## Setup URL

`https://github.com/oproto/cedar/settings/branches`

## Configuration Summary

### `main` (and `develop`, if that branch is created)

**Require pull request before merging**
- ✅ Enabled
- Required approvals: **1**
- ✅ Dismiss stale approvals

**Require status checks**
- ✅ Enabled
- ✅ Require branches up to date

**Required Status Checks (8 total)**
```
Build (ubuntu-latest)
Build (windows-latest)
Build (macos-latest)
Unit Tests (ubuntu-latest)
Unit Tests (windows-latest)
Unit Tests (macos-latest)
Cedar Validation
Validate PR
```

Confirm the exact names on the first pull request. See "Status Check Names Reference" in [BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md).

**Additional Settings**
- ✅ Require conversation resolution
- ✅ Do not allow bypassing settings
- ✅ Include administrators
- ❌ Allow force pushes (disabled)
- ❌ Allow deletions (disabled)

## Quick Verification

```bash
# Should fail (protected)
git push origin main

# Should work
git push origin feature/my-feature
```

## Common Issues

**Status checks not appearing?**
→ Run workflows at least once first

**Can't find exact status check names?**
→ Check a recent PR for exact names

**Accidentally locked out?**
→ Temporarily disable "Do not allow bypassing"

---

**Full Documentation**: [BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md)
