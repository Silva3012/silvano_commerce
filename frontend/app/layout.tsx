import type { Metadata } from "next";
import { Fraunces, Inter } from "next/font/google";
import { BetaBanner } from "@/components/layout/BetaBanner";
import "./globals.css";

const fraunces = Fraunces({
  variable: "--font-fraunces",
  subsets: ["latin"],
  weight: ["500", "600"],
});

const inter = Inter({
  variable: "--font-inter",
  subsets: ["latin"],
  weight: ["400", "500", "600"],
});

// Each store sets its own title and description in app/s/[store]/layout.tsx.
export const metadata: Metadata = {
  title: "Silvano Commerce",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html
      lang="en"
      className={`${fraunces.variable} ${inter.variable} h-full antialiased`}
    >
      <body className="min-h-full flex flex-col">
        <BetaBanner />
        {children}
      </body>
    </html>
  );
}
