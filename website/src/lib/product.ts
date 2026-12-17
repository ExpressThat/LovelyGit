export const origin = "https://www.lovelygit.com";
export const repo = "https://github.com/ExpressThat/LovelyGit";
export const docsVersion = "0.1.0";
export const latestRelease = `${repo}/releases/latest`;
export const platforms = [
  { name: "Windows", id: "win", suffix: "-Setup.exe", format: ".exe", arch: ["Intel or AMD", "Windows on Arm"] },
  { name: "macOS", id: "osx", suffix: "-Setup.pkg", format: ".pkg", arch: ["Intel", "Apple silicon"] },
  { name: "Linux", id: "linux", suffix: ".AppImage", format: ".AppImage", arch: ["Intel or AMD", "64-bit Arm"] },
] as const;
export type Platform = typeof platforms[number];
export function installer(platform: Platform, arch: "x64" | "arm64") {
  return `${latestRelease}/download/expressthat.lovelygit-${platform.id}-${arch}${platform.suffix}`;
}
