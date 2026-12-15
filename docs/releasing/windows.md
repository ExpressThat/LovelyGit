# Windows signing with Azure Artifact Signing

[Back to release setup](README.md) · [Open GitHub Actions secrets](https://github.com/ExpressThat/LovelyGit/settings/secrets/actions)

LovelyGit uses an Entra application to sign Windows builds through Azure. Azure calls the service **Artifact Signing**. The workflow retains the older `AZURE_TRUSTED_SIGNING_*` secret names for compatibility.

## 1. Find or create the signing profile

Open the [Azure portal](https://portal.azure.com/) in the company's directory. Search for **Artifact Signing Accounts**. If the release account exists, open it and check the active public trust profile before creating anything.

For first-time setup, follow [Microsoft's Artifact Signing quickstart](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart). An administrator registers **Microsoft.CodeSigning** under **Subscriptions → Resource providers**. Create the signing account in the intended region, complete public trust identity validation for the publisher, and wait for approval. The person performing validation needs the **Artifact Signing Identity Verifier** role.

In the account, open **Certificate profiles → Create**. Choose **Public Trust** and the approved publisher identity. Record the profile name exactly.

![Azure's Create certificate profile form showing the profile name, Public Trust type and verified publisher selection](https://learn.microsoft.com/en-us/azure/artifact-signing/media/artifact-signing-certificate-profile-creation.png)

*Screenshot from the [Microsoft Learn quickstart](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart).*

| GitHub secret | Where to find the value |
| --- | --- |
| `AZURE_SUBSCRIPTION_ID` | In **Subscriptions**, open the subscription that contains this signing account and copy its [Subscription ID](https://learn.microsoft.com/en-us/azure/azure-portal/get-subscription-tenant-id). |
| `AZURE_TRUSTED_SIGNING_ACCOUNT_NAME` | Copy the signing account's resource name from **Overview**. The workflow uses this as `CodeSigningAccountName`. |
| `AZURE_TRUSTED_SIGNING_CERTIFICATE_PROFILE_NAME` | In **Certificate profiles**, copy the profile name. The publisher's display name and the profile name are separate fields. |
| `AZURE_TRUSTED_SIGNING_ENDPOINT` | Match the account's **Location** to the [regional endpoint table](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart). Copy the complete HTTPS endpoint. For example, only East US uses `https://eus.codesigning.azure.net`. |

## 2. Give the release job an identity

Open [Microsoft Entra](https://entra.microsoft.com/) → **App registrations** in the same tenant. Prefer the existing LovelyGit release app. For a new one, select **New registration**, enter a descriptive name such as `LovelyGit releases`, select the single-tenant option, and register. This workflow uses a service principal and needs no redirect URI. Leave that optional example field blank.

![Microsoft's example app registration screen highlighting the name and single-tenant selection](https://learn.microsoft.com/en-us/entra/identity-platform/media/howto-create-service-principal-portal/create-app.png)

*Screenshot from [Microsoft Learn's app registration guide](https://learn.microsoft.com/en-us/entra/identity-platform/howto-create-service-principal-portal).*

| GitHub secret | Where to find the value |
| --- | --- |
| `AZURE_CLIENT_ID` | App registration → **Overview → Application (client) ID**. The object ID is a different identifier. |
| `AZURE_TENANT_ID` | App registration → **Overview → Directory (tenant) ID**. |
| `AZURE_CLIENT_SECRET` | App registration → **Certificates & secrets → Client secrets → New client secret**. Choose an expiry, add the credential and immediately copy **Value**. The **Secret ID** cannot authenticate. |

[Microsoft shows the secret value once](https://learn.microsoft.com/en-us/entra/identity-platform/how-to-add-credentials). If it is lost, create a replacement. Record the expiry and arrange rotation before it lapses. Verify the replacement before removing the older credential.

## 3. Authorize the app to sign

Assign **Artifact Signing Certificate Profile Signer** to the release app's service principal. Prefer the individual certificate profile scope using [Microsoft's profile-level instructions](https://learn.microsoft.com/en-us/azure/artifact-signing/tutorial-assign-roles). If the account is dedicated to LovelyGit and account-wide signing is intended, use **Access control (IAM) → Add → Add role assignment**, select that role, choose the app under **Members**, and review the assignment.

![Azure Access control screen showing Add and the Certificate Profile Signer role above Identity Verifier](https://learn.microsoft.com/en-us/azure/artifact-signing/media/artifact-signing-rbac-roles.png)

*Screenshot from [Microsoft Learn's role assignment tutorial](https://learn.microsoft.com/en-us/azure/artifact-signing/tutorial-assign-roles). The signing job only needs the signer role.*

## Diagnose a failed Windows job

- **Azure login for Windows signing** — check the client and tenant IDs, the subscription, and whether the client secret expired. Confirm you saved the secret value.
- **Package with Velopack and Windows signing** — check the regional endpoint, account and profile spelling, identity validation status, and the app's signer role at the intended scope. Allow time for new permissions to propagate.
- The workflow creates the metadata file on the runner. You don't need to upload a Windows certificate or add a metadata file secret.
