---
title: "Getting Started"
category: "getting-started"
order: 1
keywords: ["getting started", "build", "test", "status"]
---

[Documentation](../README.md) > Getting Started

# Getting Started

## Status

Oproto.Cedar is **pre-release and the design is in progress**. Nothing is published to NuGet, so there is nothing to install yet, and there is no schema or policy API to use yet. The repository contains a project skeleton that builds, tests and packs.

## Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
git clone https://github.com/oproto/cedar.git
cd cedar
dotnet restore
dotnet build
```

To produce the NuGet packages locally, build in Release first, because the packable projects use `GeneratePackageOnBuild`:

```bash
dotnet build -c Release /maxcpucount:1
dotnet pack -c Release --no-build
```

## Run the tests

```bash
dotnet test
```

Each library project has a `<Project>.UnitTests` project. Documentation validation has its own tests:

```bash
dotnet test tools/docs-validate.Tests -c Release
```

## Next steps

- [Roadmap](../ROADMAP.md)
- [Contributing](../../CONTRIBUTING.md)
