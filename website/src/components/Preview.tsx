"use client";
import { useState } from "react";
import { GitFork, Columns2, Command, Palette } from "lucide-react";
import { Zoom } from "./Zoom";
import { Screen } from "./Screen";

const views = [
  { id: "graph", name: "Commit graph", icon: GitFork, alt: "Aurora branch history, tags and merges in LovelyGit" },
  { id: "stage", name: "Split diff", icon: Columns2, alt: "A line staged from the side-by-side diff for palette.ts" },
  { id: "palette", name: "Command palette", icon: Command, alt: "The command palette with repository and branch actions" },
  { id: "appearance", name: "Themes", icon: Palette, alt: "Light and dark theme settings with a live diff preview" },
];

export function Preview() {
  const [active, select] = useState(views[0]);
  return (
    <section className="preview" aria-label="Explore LovelyGit screenshots">
      <div className="frame">
        <Screen name={active.id} alt={active.alt} priority />
      </div>
      <div className="gallery">
          <p>Windows screenshots · Aurora demo</p>
          <div role="group" aria-label="Screen preview" className="switch">
            {views.map(({name, id, icon: Icon}, i) =>
              <button key={id} aria-pressed={active.id === id} aria-label={name} onClick={() => select(views[i])}>
                <Icon size={15}/><span>{name}</span>
              </button>
            )}
          </div>
          <Zoom shot={active.id} alt={active.alt} />
      </div>
    </section>
  );
}
