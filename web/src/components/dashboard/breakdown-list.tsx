import type { Breakdown } from "@/lib/api/types";
import { formatArs, formatArsCompact, formatPct } from "@/lib/format";

/** Rows with the amount bought and the share that went to local suppliers. */
export function BreakdownList({ rows }: { rows: Breakdown[] }) {
  if (rows.length === 0) return <p className="text-muted-foreground text-sm">Sin compras.</p>;
  const max = Math.max(...rows.map((r) => r.amount), 1);
  return (
    <ul className="space-y-4">
      {rows.map((row) => (
        <li key={row.key} className="space-y-1.5">
          <div className="flex items-baseline justify-between gap-3 text-sm">
            <span className="truncate">{row.label}</span>
            <span className="shrink-0 font-mono text-xs" title={formatArs(row.amount)}>
              {formatArsCompact(row.amount)}
            </span>
          </div>
          <div className="bg-track h-2 w-full rounded-full">
            <div
              className="bg-foreground/15 relative h-full rounded-full"
              style={{ width: `${(row.amount / max) * 100}%` }}
            >
              <div
                className="bg-brand h-full rounded-full"
                style={{ width: `${row.amount > 0 ? (row.localAmount / row.amount) * 100 : 0}%` }}
              />
            </div>
          </div>
          <p className="text-muted-foreground text-xs">
            Local San Juan{" "}
            <span className="text-foreground font-mono">{formatPct(row.localPct)}</span> ·{" "}
            <span className="font-mono">{formatArsCompact(row.localAmount)}</span>
          </p>
        </li>
      ))}
    </ul>
  );
}
