import Link from "next/link";
import { faApple, faGithub, faWindows, faLinux } from "@fortawesome/free-brands-svg-icons";

const logos = { osx: faApple, win: faWindows, linux: faLinux, github: faGithub };

export function BadgeIcon({ name, size = 20 }: { name: keyof typeof logos; size?: number }) {
  const [width, height, , , d] = logos[name].icon;
  return (
    <svg width={size} height={size} viewBox={`0 0 ${width} ${height}`} aria-hidden="true" fill="currentColor">
      <path d={String(d)} />
    </svg>
  );
}

export function Brand() {
  return (
    <Link href="/" className="brand" aria-label="LovelyGit home">
      <img src="/icons/brand.png" width="144" height="112" alt="" />
      LovelyGit
    </Link>
  );
}
