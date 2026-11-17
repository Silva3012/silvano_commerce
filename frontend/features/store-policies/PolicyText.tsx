import { ReactNode } from "react";

type Block = { type: "heading"; text: string } | { type: "list"; items: string[] } | { type: "paragraph"; text: string };

/**
 * Splits a policy's plain text into blocks: "## " lines are headings, runs of "- " lines are lists, and other lines
 * group into paragraphs (a blank line ends one). Everything stays text, so nothing an owner types is run as HTML.
 */
export function parsePolicyText(body: string): Block[] {
  const blocks: Block[] = [];
  let paragraph: string[] = [];
  let list: string[] = [];

  const flush = () => {
    if (paragraph.length) blocks.push({ type: "paragraph", text: paragraph.join(" ") });
    if (list.length) blocks.push({ type: "list", items: list });
    paragraph = [];
    list = [];
  };

  for (const raw of body.split(/\r?\n/)) {
    const line = raw.trim();
    if (!line) {
      flush();
    } else if (line.startsWith("## ")) {
      flush();
      blocks.push({ type: "heading", text: line.slice(3).trim() });
    } else if (line.startsWith("- ")) {
      if (paragraph.length) flush();
      list.push(line.slice(2).trim());
    } else {
      if (list.length) flush();
      paragraph.push(line);
    }
  }
  flush();
  return blocks;
}

export function PolicyText({ body }: { body: string }) {
  return (
    <div className="flex flex-col gap-4 text-[15px] leading-relaxed text-ink">
      {parsePolicyText(body).map((block, index): ReactNode => {
        switch (block.type) {
          case "heading":
            return (
              <h2 key={index} className="font-display text-xl font-medium mt-4">
                {block.text}
              </h2>
            );
          case "list":
            return (
              <ul key={index} className="list-disc pl-5 flex flex-col gap-1.5">
                {block.items.map((item, i) => (
                  <li key={i}>{item}</li>
                ))}
              </ul>
            );
          default:
            return <p key={index}>{block.text}</p>;
        }
      })}
    </div>
  );
}
