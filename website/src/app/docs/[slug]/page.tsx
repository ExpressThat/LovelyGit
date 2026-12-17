import { guides } from "@/lib/guides";
import { GuidePage, guideMetadata } from "@/components/Guide";

type Page = { params: Promise<{ slug: string }> };
export const dynamicParams = false;
export function generateStaticParams() {
  return guides.slice(1).map(({ slug }) => ({ slug }));
}
export async function generateMetadata({ params }: Page) {
  return guideMetadata((await params).slug);
}
export default async function Article({ params }: Page) {
  return <GuidePage slug={(await params).slug}/>;
}
