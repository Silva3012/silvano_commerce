import type { Metadata } from "next";
// The fonts ship with the app from npm (Fontsource, OFL) instead of next/font/google, which downloaded them from
// Google on every build and kept failing the Docker build when that download did. Each is one variable font, split
// by character set, so pages load only the subsets they use.
import "@fontsource-variable/inter/wght.css";
import "@fontsource-variable/fraunces/wght.css";
import { BetaBanner } from "@/components/layout/BetaBanner";
import "./globals.css";

// Each store sets its own title and description in app/s/[store]/layout.tsx.
export const metadata: Metadata = {
  title: "Silvano Commerce",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html
      lang="en"
      className="h-full antialiased"
    >
      <body className="min-h-full flex flex-col">
        <BetaBanner />
        {children}
      </body>
    </html>
  );
}
