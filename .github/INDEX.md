# GitHub Configuration Documentation Index

This directory contains all CI/CD workflows and configuration documentation for the Oproto.Cedar project.

## 📋 Quick Start

**New to the CI/CD setup?** Start here:

1. Read [WORKFLOWS.md](./WORKFLOWS.md) for an overview
2. Review [SETUP_COMPLETION_CHECKLIST.md](./SETUP_COMPLETION_CHECKLIST.md) to see what is done
3. Follow [MANUAL_SETUP_REQUIRED.md](./MANUAL_SETUP_REQUIRED.md) and [BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md) to complete the manual setup

## 📚 Documentation Files

### Overview and Status
- **[WORKFLOWS.md](./WORKFLOWS.md)** - Overview of all workflows and configuration
- **[SETUP_COMPLETION_CHECKLIST.md](./SETUP_COMPLETION_CHECKLIST.md)** - Track setup progress and completion

### Manual Setup Required
- **[MANUAL_SETUP_REQUIRED.md](./MANUAL_SETUP_REQUIRED.md)** - Manual configuration steps for GitHub and NuGet.org
- **[BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md)** - Detailed step-by-step setup guide
- **[BRANCH_PROTECTION_QUICK_REFERENCE.md](./BRANCH_PROTECTION_QUICK_REFERENCE.md)** - Quick reference card

### CI/CD Guides
- **[CI_CD_GUIDE.md](./CI_CD_GUIDE.md)** - CI/CD pipeline documentation

## 🔧 Workflows

Located in [workflows/](./workflows/):

- `build.yml` - Build validation across platforms
- `test.yml` - Unit tests and Cedar validation
- `release.yml` - Automated package building, releases and NuGet publishing
- `pr-validation.yml` - PR validation and checks
- `failure-notification.yml` - Automatic issue creation for failures
- `docs-validation.yml` - Documentation snippet, banned-pattern and link validation

Dependency update configuration is in [dependabot.yml](./dependabot.yml).

## ⚠ Action Required

**Branch protection rules, the `production` environment, the `NUGET_USER` variable and the NuGet.org trusted publishing policies must be configured manually.**

See [MANUAL_SETUP_REQUIRED.md](./MANUAL_SETUP_REQUIRED.md) for instructions.

## 🎯 Quick Links

- **Manual Setup**: [MANUAL_SETUP_REQUIRED.md](./MANUAL_SETUP_REQUIRED.md)
- **Setup Guide**: [BRANCH_PROTECTION_SETUP.md](./BRANCH_PROTECTION_SETUP.md)
- **Quick Reference**: [BRANCH_PROTECTION_QUICK_REFERENCE.md](./BRANCH_PROTECTION_QUICK_REFERENCE.md)
- **Completion Checklist**: [SETUP_COMPLETION_CHECKLIST.md](./SETUP_COMPLETION_CHECKLIST.md)
- **GitHub Settings**: `https://github.com/oproto/cedar/settings/branches`

## 📖 Related Documentation

- [CHANGELOG.md](../CHANGELOG.md) - Project changelog
- [CONTRIBUTING.md](../CONTRIBUTING.md) - Contribution guidelines
- [README.md](../README.md) - Project README
- [PLACEHOLDERS.md](../PLACEHOLDERS.md) - Values that must be confirmed before the first release

## 🆘 Support

For issues or questions:
1. Check troubleshooting sections in the relevant documentation
2. Review GitHub Actions logs for workflow issues
3. Create an issue in the repository with details
