import { createElement as h, type CSSProperties, type ReactNode } from "react";
import { ImageResponse } from "next/og";
import { origin } from "./product";

export type Card = {title: string; category: string; height: number; shot: string};
type Font = {name: string; weight: 400 | 600; data: ArrayBuffer};
const uri = (buffer: ArrayBuffer) => "data:image/png;base64," + Buffer.from(buffer).toString("base64");

function box(style: CSSProperties, ...children: ReactNode[]) {
  return h("div", {style:{display:"flex", ...style}}, ...children);
}

function graph() {
  return h("svg", {width:1200, height:186, viewBox:"0 0 1200 186", style:{position:"absolute", bottom:0}},
    ...["#68d9ff","#889cff","#bd88ff"].map((color, index) => {
      const x = 632 + index * 122;
      const y = 108 + index * 29;
      return h("g", {key:index, stroke:color, fill:"none", strokeWidth:2},
        h("path", {d:`M${x - 240} 198 C${x-94} 198 ${x-138} ${y} ${x} ${y} H1200`, opacity:0.5}),
        h("circle", {cx:x + 32, cy:y, r:8, fill:"#0b1021"}),
        h("circle", {cx:x + 32, cy:y, r:3, fill:color}),
      );
    })
  );
}

export async function renderCard(
  { title, category, height }: Card, fonts: Font[], brand: ArrayBuffer, image: ArrayBuffer,
) {
  const png = new DataView(image);
  if (png.getUint32(0) !== 0x89504e47) throw Error("Expected a PNG screenshot");
  const shotHeight = Math.round(570 * png.getUint32(20) / png.getUint32(16));
  const content = box({
    width:"100%", height:"100%", position:"relative", color:"#f6f8ff",
    fontFamily:"Geist", backgroundColor:"#06080f",
    backgroundImage:"radial-gradient(ellipse at 78% 50%, #34245b, transparent 65%), radial-gradient(ellipse at 12% 100%, #102b50, transparent 65%)",
  },
    graph(),
    box({position:"absolute",left:66,top:46,alignItems:"center",fontSize:38,fontWeight:600,letterSpacing:-2},
      h("img", {width:68, height:53, src:uri(brand)}), box({marginLeft:12},"LovelyGit")),
    box({position:"absolute",left:66,top:135,width:478,height:height-267,flexDirection:"column",justifyContent:"center"},
      box({fontSize:19,color:"#8edfff",fontWeight:600,letterSpacing:2.7},category.toUpperCase()),
      box({fontSize:title.length>22?61:68,letterSpacing:-3.1,lineHeight:1.08,fontWeight:600,marginTop:18},title)),
    box({position:"absolute",left:66,bottom:58,fontSize:24,color:"#bbcae8"},new URL(origin).hostname),
    box({position:"absolute",right:42,top:Math.round((height - shotHeight)/2)-9,
      padding:8,borderRadius:18,border:"1px solid #839ada", backgroundColor:"#222e50"},
      h("img",{src:uri(image),width:570,height:shotHeight,style:{borderRadius:10}})),
  );
  return new ImageResponse(content, {width:1200, height, fonts}).arrayBuffer();
}
