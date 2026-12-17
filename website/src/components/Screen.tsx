const dimensions: Record<string, [number, number]> = {
  bisect: [1333, 894], conflict: [1403, 934], identity: [1403, 934],
  lfs: [1243, 844], modules: [1243, 844], sparse: [1243, 844],
  patch: [1423, 954], tag: [1423, 954], undo: [1423, 954],
};

export function Screen({name, alt, priority = false}: {name: string; alt: string; priority?: boolean}) {
  const [width, height] = dimensions[name] ?? [1323, 794];
  return (
    <picture>
      {priority && <link rel="preload" as="image" media="(max-width: 680px)"
        type={name === "graph" ? "image/avif" : "image/webp"}
        href={name === "graph" ? "/previews/graph-small.avif" : `/previews/${name}.webp`} fetchPriority="high"/>}
      {priority && <link rel="preload" as="image" media="(min-width: 681px)" type="image/avif"
        href={`/previews/${name}.avif`} fetchPriority="high"/>}
      {name === "graph" && <source media="(max-width: 680px)" type="image/avif" srcSet="/previews/graph-small.avif"/>}
      <source media="(max-width: 680px)" srcSet={`/previews/${name}.webp`}/>
      <source type="image/avif" srcSet={`/previews/${name}.avif`}/>
      <img src={`/screens/${name}.png`} width={width} height={height} alt={alt}
        loading={priority ? "eager" : "lazy"} fetchPriority={priority ? "high" : "auto"} />
    </picture>
  );
}
