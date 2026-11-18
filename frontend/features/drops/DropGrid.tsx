import { Drop } from "@/types/drop";
import { DropCard } from "./DropCard";

/** Drops as a grid of cards. Rendered on the server per request, so "past" is judged at request time. */
export function DropGrid({ store, drops, now }: { store: string; drops: Drop[]; now: number }) {
  return (
    <div className="grid gap-7" style={{ gridTemplateColumns: "repeat(auto-fill, minmax(260px, 1fr))" }}>
      {drops.map((drop) => (
        <DropCard key={drop.id} store={store} drop={drop} now={now} />
      ))}
    </div>
  );
}
