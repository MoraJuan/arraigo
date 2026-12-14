import { CircleCheck, CircleX, TriangleAlert } from "lucide-react";
import type { ValidationFinding } from "@/lib/api/types";
import { severityLabel } from "@/lib/labels";

export function FindingsList({
  findings,
  emptyText = "Sin observaciones: la documentación es coherente.",
}: {
  findings: ValidationFinding[];
  emptyText?: string;
}) {
  if (findings.length === 0)
    return (
      <p className="text-muted-foreground flex items-center gap-2 text-sm">
        <CircleCheck className="text-success size-4" strokeWidth={1.5} />
        {emptyText}
      </p>
    );

  const sorted = [...findings].sort((a, b) =>
    a.severity === b.severity ? 0 : a.severity === "Error" ? -1 : 1,
  );

  return (
    <ul className="space-y-2">
      {sorted.map((finding, i) => {
        const isError = finding.severity === "Error";
        return (
          <li
            key={`${finding.code}-${i}`}
            className={`flex gap-3 rounded-lg border p-3 text-sm ${isError ? "border-danger/25 bg-danger/5" : "border-warning/30 bg-warning/8"}`}
          >
            {isError ? (
              <CircleX className="text-danger mt-0.5 size-4 shrink-0" strokeWidth={1.5} />
            ) : (
              <TriangleAlert className="text-warning mt-0.5 size-4 shrink-0" strokeWidth={1.5} />
            )}
            <div className="min-w-0 space-y-0.5">
              <p>{finding.message}</p>
              <p className="text-muted-foreground text-xs">
                <span className="font-mono">{finding.code}</span> ·{" "}
                {severityLabel[finding.severity]}
              </p>
            </div>
          </li>
        );
      })}
    </ul>
  );
}
