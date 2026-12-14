import { formatPct } from "@/lib/format";
import { cn } from "@/lib/utils";

const clamp = (n: number) => Math.max(0, Math.min(100, n));

/** Thin progress bar with a dashed target marker (verdict checklist). */
export function ThinTargetBar({
  value,
  target,
  passed,
}: {
  value: number;
  target: number;
  passed: boolean;
}) {
  return (
    <div
      className="bg-track relative h-1.5 w-full rounded-full"
      role="img"
      aria-label={`${formatPct(value)} de ${formatPct(target)} requerido`}
    >
      <div
        className={cn("h-full rounded-full", passed ? "bg-success" : "bg-danger")}
        style={{ width: `${clamp(value)}%` }}
      />
      <span
        className="border-foreground/60 absolute -top-1 -bottom-1 border-l border-dashed"
        style={{ left: `${clamp(target)}%` }}
      />
    </div>
  );
}

/** Large bar used in the dashboard: value inside, dashed "META x%" line. */
export function LargeTargetBar({
  value,
  target,
  tone,
}: {
  value: number | null;
  target: number;
  tone: "success" | "warning" | "danger";
}) {
  const fill = { success: "bg-success", warning: "bg-warning", danger: "bg-danger" }[tone];
  const v = value ?? 0;
  return (
    <div className="pb-5">
      <div
        className="bg-track relative h-9 w-full rounded-md"
        role="img"
        aria-label={`${formatPct(value)} con meta ${formatPct(target, 0)}`}
      >
        <div
          className={cn(
            "flex h-full min-w-12 items-center justify-end rounded-md px-2.5 transition-[width] duration-700",
            fill,
            value === null && "min-w-0",
          )}
          style={{ width: `${clamp(v)}%` }}
        >
          {value !== null && (
            <span className="dark:text-background font-mono text-sm font-semibold text-white">
              {formatPct(value)}
            </span>
          )}
        </div>
        <div
          className="border-foreground/70 absolute -top-1.5 -bottom-1.5 border-l-2 border-dashed"
          style={{ left: `${clamp(target)}%` }}
        >
          <span className="text-muted-foreground absolute top-full mt-1 -translate-x-1/2 font-mono text-[10px] font-medium whitespace-nowrap">
            META {formatPct(target, 0)}
          </span>
        </div>
      </div>
    </div>
  );
}
