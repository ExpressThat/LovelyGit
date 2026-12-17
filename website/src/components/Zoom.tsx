"use client";

import { Maximize2, X, ZoomIn, ZoomOut } from "lucide-react";
import { useId, useRef, useState } from "react";
import { fittedImage } from "@/lib/screens";

type Props = { shot: string; alt: string; children?: React.ReactNode };

export function Zoom({ shot, alt, children }: Props) {
  const modal = useRef<HTMLDialogElement>(null);
  const title = useId();
  const [actual, setActual] = useState(false);
  const [opened, setOpened] = useState(false);
  const [fallback, setFallback] = useState(false);
  const original = `/screens/${shot}.png`;
  return (
    <>
      <button className={children ? "image-link" : "expand"}
        aria-label={`Enlarge screenshot — ${alt}`} aria-haspopup="dialog"
        onClick={() => {
          setOpened(true);
          setFallback(false);
          modal.current?.showModal();
        }}>
        {children}
        <Maximize2 size={16} />
      </button>
      <dialog ref={modal} className="viewer" aria-labelledby={title} onClose={() => {
        setActual(false);
        setOpened(false);
      }}
        onClick={event => {
          if (event.target === modal.current) modal.current?.close();
        }}>
        <div className="viewer-head">
          <span id={title}>{alt}</span>
          <button aria-label={actual ? "Fit screenshot to window" : "View at original size"}
            onClick={() => setActual(!actual)}>{actual ? <ZoomOut size={19}/> : <ZoomIn size={19}/>}</button>
          <button aria-label="Close screenshot" onClick={() => modal.current?.close()}><X size={20}/></button>
        </div>
        <div className="viewer-image" tabIndex={0} role="region" aria-label="Full size screenshot">
          {/* A new element clears the browser's srcset density correction for the original. */}
          {opened && <img key={actual || fallback ? "source" : "fit"}
            src={original} alt={alt} className={actual ? "original" : undefined}
            srcSet={actual || fallback ? undefined : fittedImage(original)}
            sizes={actual || fallback ? undefined : "96vw"}
            onError={() => setFallback(true)}/>}
        </div>
      </dialog>
    </>
  );
}
