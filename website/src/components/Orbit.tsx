// Commit paths are drawn from the outside of the page into the product preview.
const lanes = [
  ["M-60 125H88c106 0 89 138 194 138h65c96 0 96 143 199 143", 124, 132],
  ["M-60 208H76c81 0 96 121 178 121h57c83 0 88 106 174 106", 254, 329],
  ["M-60 265H48c69 0 76 122 165 122h61c70 0 105 80 173 80", 53, 265],
  ["M-60 294H65c74 0 81-86 148-86h38c42 0 47 55 92 55", 219, 208],
  ["M-60 354H32c76 0 82 81 162 81h114", 100, 388],
] as const;

function Paths({ right }: { right?: boolean }) {
  const id = right ? "violet" : "azure";
  return (
    <g transform={right ? "translate(1440 -19) scale(-1 1)" : undefined}>
      <defs>
        <linearGradient id={id} gradientUnits="userSpaceOnUse" x1="0" x2="490">
          <stop stopColor="currentColor" stopOpacity=".25"/>
          <stop offset=".35" stopColor="currentColor" stopOpacity=".95"/>
          <stop offset=".86" stopColor="currentColor" stopOpacity=".22"/>
          <stop offset="1" stopColor="currentColor" stopOpacity="0"/>
        </linearGradient>
      </defs>
      {lanes.map(([d, x, y], i) => (
        <g key={d} opacity={[.38, .95, .8, .54, .6][i]}>
          <path d={d} stroke={`url(#${id})`} strokeWidth={i === 1 ? 1.9 : 1.25} fill="none"/>
          <circle r={i === 1 ? 7 : 5} cx={x} cy={y} fill="#080a16" stroke="currentColor" strokeWidth="2"/>
          <circle className="glow" r={i === 1 ? 3 : 2} cx={x} cy={y} fill="currentColor" />
        </g>
      ))}
      <circle cx="76" cy="208" r="4" fill="currentColor" className="glow"/>
      <circle cx="213" cy="387" r="5" stroke="currentColor" strokeWidth="2" fill="#090e1b"/>
    </g>
  );
}

export function Orbit() {
  return (
    <div className="orbit" aria-hidden="true">
      <svg viewBox="0 0 1440 520" preserveAspectRatio="none">
        <g color="#48cdff"><Paths /></g>
        <g color="#a487ff"><Paths right/></g>
        <defs>
          <pattern id="stars" width="360" height="260" patternUnits="userSpaceOnUse">
            {Array.from({ length: 13 }, (_, i) => (
              <circle key={i} cx={((i + 57) * 997) % 360} cy={(i * i * 67 + 32) % 255}
                r={i % 6 ? .8 : 1.4} opacity={(i % 9 + 1) / 17} fill={i % 2 ? "#8bb2ff" : "#eaeaff"}/>
            ))}
          </pattern>
        </defs>
        <rect width="100%" height="100%" fill="url(#stars)"/>
      </svg>
    </div>
  );
}
