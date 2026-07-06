# Contributing to ArchGuard.NET

Thanks for your interest in contributing. ArchGuard.NET is a small, focused library. Contributions that improve architecture testing and baseline support are welcome.

## Before you start

- Search [existing issues](https://github.com/kearns2000/ArchGuard.NET/issues) to avoid duplicate work.
- For large changes (new rules, API changes, baseline behaviour), open an issue first to discuss approach.
- Keep pull requests focused. One feature or fix per PR is easier to review.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Any editor (VS, VS Code, Rider)

## Getting started

```bash
git clone https://github.com/kearns2000/ArchGuard.NET.git
cd ArchGuard.NET
dotnet build
dotnet test
```

## Project layout

```text
src/ArchGuard.Net/           # Library
  Rules/                     # Architecture rules (SF001-SF006)
  Options/                   # Rule configuration types
  Reporting/                 # Failure output and Mermaid writer
tests/ArchGuard.Net.Tests/   # xUnit tests
```

## Making changes

- Match existing naming and style.
- Use UK English in comments, docs, and XML documentation.
- Do not use em dashes in comments or documentation.
- Add or update tests for behaviour changes.
- Keep the library lightweight. Avoid turning it into a heavy architecture framework.

## Running tests

```bash
dotnet test -c Release
```

## Pull requests

1. Fork the repository and create a branch from `main`.
2. Make your changes with tests.
3. Ensure `dotnet build -c Release` and `dotnet test -c Release` pass.
4. Open a pull request with a clear description of the change and why it helps.

Please read our [Code of Conduct](CODE_OF_CONDUCT.md) before participating.

## Licence

By contributing, you agree that your contributions will be licensed under the MIT Licence.
