# macOS signing and notarization

[Back to release setup](README.md) · [Open GitHub Actions secrets](https://github.com/ExpressThat/LovelyGit/settings/secrets/actions)

You'll need access to the ExpressThat LTD Apple Developer Program team and a Mac with the signing keys. LovelyGit distributes its app and installer outside the Mac App Store.

## 1. Find the two signing identities

Open **Keychain Access → login → My Certificates** on the signing Mac. Look for these identities. Expand each one and confirm you see its private key.

| Identity expected by [Velopack in the workflow](../../.github/workflows/release.yml) | Purpose | Export filename |
| --- | --- | --- |
| `Developer ID Application: ExpressThat LTD` | Signs the app bundle | `application.p12` |
| `Developer ID Installer: ExpressThat LTD` | Signs the installer package | `installer.p12` |

The displayed name may also show the team ID. If the publisher changes, review both identity arguments in the workflow. Replacing GitHub secrets alone won't change those names.

If either identity is missing, check the team's secure signing backup or the original Mac. A downloaded `.cer` contains only the public certificate. For a new identity, have the **Account Holder** follow [Apple's Developer ID instructions](https://developer.apple.com/help/account/certificates/create-developer-id-certificates/).

1. On the signing Mac, use **Keychain Access → Certificate Assistant → Request a Certificate From a Certificate Authority**. Follow [Apple's CSR instructions](https://developer.apple.com/help/account/certificates/create-a-certificate-signing-request/) and save the request to disk.
2. In [Certificates, Identifiers & Profiles](https://developer.apple.com/account/resources/certificates/list), choose **+**, select the appropriate Developer ID certificate type, and upload the request. Download the certificate and open it on the Mac that created the request.
3. Repeat for the other identity if needed. Confirm each appears with a private key and is still valid.

## 2. Export and encode each identity

Select the application identity in **My Certificates**. Choose **File → Export Items** and **Personal Information Exchange (.p12)**. Save to a private folder outside the checkout. Choose a strong export password. Repeat for the installer using **the same export password** because the workflow passes one password to both imports.

![Keychain Access export sheet with Personal Information Exchange (.p12) selected](https://developer.apple.com/library/archive/technotes/tn2326/Art/tn2326_FigExportSheetA.png)

*Apple's [archived export example](https://developer.apple.com/library/archive/technotes/tn2326/_index.html) shows the file format. Use the Developer ID identities above. The current [Keychain Access guide](https://support.apple.com/guide/keychain-access/import-and-export-keychain-items-kyca35961/mac) covers the export menu.*

From the private export directory on macOS, run one command at a time. Each copies the encoded file to the clipboard. Save the corresponding GitHub secret before running the next command.

| GitHub secret | What to enter |
| --- | --- |
| `BUILD_CERTIFICATE_BASE64` | Run `base64 -i application.p12 \| pbcopy` and paste the result. |
| `INSTALLER_CERTIFICATE_BASE64` | Run `base64 -i installer.p12 \| pbcopy` and paste the result. |
| `P12_PASSWORD` | The shared password you chose for both exports. |
| `KEYCHAIN_PASSWORD` | Generate a separate random password in your password manager. The runner uses it for a temporary keychain. Your Mac login password stays private. |

Clear the clipboard afterwards with `pbcopy < /dev/null`. Base64 is reversible. Treat the encoded strings and both files as private keys. See [GitHub's macOS runner instructions](https://docs.github.com/en/actions/how-tos/deploy/deploy-to-third-party-platforms/sign-xcode-applications) for how the keychain import works.

## 3. Configure notarization

| GitHub secret | Where to get the value |
| --- | --- |
| `APPLE_ID` | The Apple Account sign-in email for a member authorized to notarize for this developer team. |
| `APPLE_TEAM` | Sign in to [Apple Developer](https://developer.apple.com/account/) and open **Membership details**. Copy the [10-character Team ID](https://developer.apple.com/help/glossary/team-id/) for ExpressThat LTD. |
| `APPLE_PASSWORD` | With two-factor authentication enabled, go to [account.apple.com](https://account.apple.com/) → **Sign-In and Security → App-Specific Passwords**. Generate a password for LovelyGit releases and save it immediately. Keep your normal Apple Account password out of GitHub. |

The runner creates a [notarytool profile](https://developer.apple.com/documentation/technotes/tn3147-migrating-to-the-latest-notarization-tool) named `velopack-profile`. You don't need a profile file or an App Store Connect API key for this workflow.

## Diagnose a failed Mac job

- **Base64 decoding or security import** — check both encoded files, private keys, and the shared export password. An exported public certificate alone cannot sign a build.
- **No matching signing identity** — compare the two names above, check expiry dates and make sure the certificates belong to the selected team.
- **notarytool rejects credentials** — check the team and email together. [Apple revokes app-specific passwords](https://support.apple.com/en-us/102654) when the main account password changes. Generate a new one and update `APPLE_PASSWORD` if needed.
