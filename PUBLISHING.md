# Publishing to NuGet

ArchGuard.NET uses [NuGet trusted publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) from GitHub Actions. No long-lived API keys are stored in the repo.

Release 1.1.0 publishes two package IDs at the same version:

- `ArchGuard.Net`
- `ArchGuard.Net.Cli`

The owner should authorise both IDs for trusted publishing from workflow `ci.yml`.

## One-time setup (maintainers)

### 1. Create a trusted publishing policy on nuget.org

1. Sign in at [nuget.org](https://www.nuget.org)
2. Click your username → **Trusted Publishing**
3. **Add new policy** with:

| Field | Value |
|-------|-------|
| Policy name | `archguard-net` (or any label) |
| Package owner | Your nuget.org account |
| Repository owner | `kearns2000` |
| Repository | `ArchGuard.NET` |
| Workflow file | `ci.yml` |
| Environment | *(leave empty)* |

The workflow file must be exactly `ci.yml`, not the full path.

If nuget.org requires a separate policy per package ID, add the same repository and workflow details for `ArchGuard.Net.Cli`.

Docs: [Trusted Publishing on Microsoft Learn](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)

### 2. Add a GitHub repository secret

**Settings → Secrets and variables → Actions → New repository secret**

| Name | Value |
|------|-------|
| `NUGET_USER` | Your **nuget.org username** (profile name, not your email) |

Trusted publishing still needs your NuGet username for the login step; the temporary API key comes from OIDC.

### 3. Publish a version

1. Ensure `<Version>` in `src/ArchGuard.Net/ArchGuard.Net.csproj` and `src/ArchGuard.Net.Cli/ArchGuard.Net.Cli.csproj` is correct
2. Commit and push to `main`
3. Create and push a version tag:

```bash
git tag v1.1.0
git push origin v1.1.0
```

4. Watch **Actions → ci** on GitHub
5. After validation, the packages appear at:
   - https://www.nuget.org/packages/ArchGuard.Net
   - https://www.nuget.org/packages/ArchGuard.Net.Cli

## Releasing a new version

1. Bump `<Version>` in both package projects
2. Commit, push to `main`
3. Tag and push: `git tag v1.1.0 && git push origin v1.1.0`

Each tag triggers build → test → pack → trusted publish. Pull requests cannot publish.

## Notes

- Tags must match `v*` (e.g. `v1.0.0`, `v1.1.0`)
- The tag version must match both package versions
- NuGet does not allow republishing the same version. Bump the version for every release.
- The temporary API key from `NuGet/login@v1` expires in about an hour. Push immediately after login.
- Do **not** store a `NUGET_API_KEY` secret. Trusted publishing replaces that.
- Package readme images must use an [allowlisted domain](https://learn.microsoft.com/en-us/nuget/nuget-org/package-readme-on-nuget-org#allowed-domains-for-images) (e.g. `raw.githubusercontent.com`). Relative paths like `icon.png` do not render on nuget.org
- Only the publish job has `id-token: write`.
