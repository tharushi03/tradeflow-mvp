
import type { Metadata } from "next";
import ActingUser from "./ActingUser";

export const metadata: Metadata = {
  title: "TradeFlow",
  description: "Record, import and manage trade transactions",
};

export default function RootLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <html lang="en">
      <body
        style={{
          fontFamily: "system-ui, sans-serif",
          margin: 0,
          padding: "2rem",
        }}
      >
        <ActingUser />
        {children}
      </body>
    </html>
  );
}
