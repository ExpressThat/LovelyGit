# Quick start

Install LovelyGit on Windows, macOS or Linux, create or clone your first Git repository and make a local commit.

## Install LovelyGit

The screenshots follow sample projects on Windows. Your window controls and folder picker may look different.

[Choose your download](/download) for Windows, macOS or Linux. x64 suits most Intel and AMD computers. Apple silicon and other 64-bit Arm machines use ARM64. The release includes Git and Git LFS.

- **Windows** — run the downloaded .exe installer. Use the app shortcut after setup.
- **macOS** — open the .pkg and follow the installer prompts. Launch LovelyGit from Applications.
- **Linux** — allow the downloaded AppImage to execute in its file permissions, then open it. Keep the AppImage somewhere you can find it again.

Only the installer or AppImage is needed. The release feed and package files alongside the downloads support updates.

## Choose a starting point

![The New Tab screen offers three ways to start.](/screens/welcome.png)

- **Open Repo** opens a folder already managed by Git. Choose its root folder, the one containing .git. Your files stay where they are.
- **New Repository** creates a local project in a new folder. Start here if you want to practise without touching existing work.
- **Clone Repository** copies an existing project from a remote. You need its Git URL and permission to read it.

## Create a practice project

1. Select **New Repository**. Enter a project name such as `Aurora`.
2. Choose a parent folder under **Location**. LovelyGit combines this folder with your project name.
3. Leave the initial branch as `main` unless your team uses another name. Select **Create and open**.
4. Check the new tab and branch label. If creation fails, check the destination before trying again. Avoid reusing a nonempty folder.

![The new repository form separates the project name, parent location and initial branch.](/screens/new.png)

## Clone an existing project

Copy the HTTPS or SSH clone URL from the hosting service. Enter it in **Repository URL**, select a destination folder and review the repository folder name. Keep credentials out of the address.

![Clone settings with switches for shallow history and submodules.](/screens/clone.png)

**Shallow clone** reduces the history downloaded initially. Older commits, blame and merge bases may be unavailable. Leave this off if you plan to investigate past changes. Enable **Initialize submodules** when you need the nested repositories listed in the project. Each can require separate access.

Select **Clone and open**. If authentication fails, check the URL and your Git credentials or SSH key. Check the destination for partial files before retrying.

## Make a first commit

Create a text file in the practice folder with your editor and save it. Open **Working Changes**, inspect the new file and stage it. Expand **Commit staged changes**, review the name and email, give the commit a short title, then choose **Commit**.

The graph should show the new commit. Your branch now includes it locally. To share it, [configure a remote](/docs/remotes) and [push your branch](/docs/sync). For finer control try [staging a single line](/docs/staging).
