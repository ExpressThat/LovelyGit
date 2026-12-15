# Set up LovelyGit release signing

The [release workflow](../../.github/workflows/release.yml) needs **14 GitHub Actions secrets**. You can build and test locally without these credentials.

| Build | What you need | Setup |
| --- | --- | --- |
| Windows x64 and ARM64 | 7 values for Microsoft Entra and Azure Artifact Signing | [Configure Windows signing](windows.md) |
| macOS Intel and Apple silicon | 7 values for Developer ID signing and notarization | [Configure Mac signing](macos.md) |
| Linux x64 and ARM64 | No additional credentials | The job packages AppImages |
| Download previous releases and create a draft | GitHub supplies [`GITHUB_TOKEN`](https://docs.github.com/en/actions/concepts/security/github_token) to each job | The workflow requests `contents: write` |

## Where to save each value

1. Open [LovelyGit → Settings → Secrets and variables → Actions](https://github.com/ExpressThat/LovelyGit/settings/secrets/actions). If you're releasing a fork, use its settings and check the signing identities first. Ask a repository administrator for access if needed.

   ![GitHub repository navigation with Settings highlighted](https://docs.github.com/assets/cb-28260/images/help/repository/repo-actions-settings.png)

2. Choose **Secrets**. The workflow reads repository secrets or organization secrets shared with this repository. It has no deployment environment configured.

   ![The Secrets tab in Actions secrets and variables](https://docs.github.com/assets/cb-57155/images/help/repository/actions-secrets-tab.png)

3. Select **New repository secret**. Copy one name exactly from the Windows or Mac guide into **Name**. Paste its value alone into **Secret**, then select **Add secret**. Use **Update** for an existing entry.
4. Repeat for each row. Keep the originals in a team password manager or secure signing vault. GitHub lets you replace a saved value without revealing it.

The screenshots above come from [GitHub's instructions for Actions secrets](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets). All screenshots in this guide load directly from the providers and use example accounts.

## Check the setup without publishing

Compare the names in **Repository secrets** and any shared **Organization secrets** with the tables in [Windows](windows.md) and [macOS](macos.md). Identifiers and endpoints go under **Secrets** too, because the workflow reads them through `secrets.*`.

This PowerShell command lists the names required by the checked-out workflow, excluding the built-in token. It never reads credentials.

```powershell
Select-String -Path .github/workflows/release.yml -Pattern 'secrets\.([A-Z0-9_]+)' -AllMatches |
    ForEach-Object { $_.Matches } |
    ForEach-Object { $_.Groups[1].Value } |
    Where-Object { $_ -ne 'GITHUB_TOKEN' } |
    Sort-Object -Unique
```

If you have the [GitHub CLI](https://cli.github.com/manual/gh_secret_list) and repository access, run `gh secret list --repo ExpressThat/LovelyGit` to see repository secret names and update dates. Check inherited access separately in GitHub. Names alone cannot verify passwords, expiry dates or signing permissions.

## What starts a release

Pushing a version tag like `v1.2.3` or `v1.2.3-beta.1` starts the [Release workflow](https://github.com/ExpressThat/LovelyGit/actions/workflows/release.yml). Only tag reviewed code. Restrict who can change release workflows and push release tags, as these jobs use signing credentials.

All six packaging jobs must succeed before **Draft GitHub release** runs. A version containing a hyphen sets the prerelease flag. Check the draft's version, platform installers and update assets before publishing it manually.

If the draft is missing, open the failed matrix job and check the first failed step. The platform guides map those steps to the relevant credentials. Never print secrets in logs or attach screenshots of populated secret forms.
