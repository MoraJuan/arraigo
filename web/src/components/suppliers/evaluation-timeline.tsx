import type { Evaluation, Regime } from "@/lib/api/types";
import { formatDate, formatDateTime } from "@/lib/format";
import { regimeLabel } from "@/lib/labels";
import { cn } from "@/lib/utils";

const REGIMES: Regime[] = ["SanJuan2827M", "Rigi"];

/** Append-only evaluation history, one vertical timeline per regime (newest first). */
export function EvaluationTimeline({ evaluations }: { evaluations: Evaluation[] }) {
  return (
    <div className="grid gap-6 md:grid-cols-2">
      {REGIMES.map((regime) => {
        const items = evaluations
          .filter((e) => e.regime === regime)
          .sort((a, b) => b.evaluatedAt.localeCompare(a.evaluatedAt));
        return (
          <div key={regime}>
            <h3 className="mb-3 text-sm font-medium">{regimeLabel[regime]}</h3>
            {items.length === 0 ? (
              <p className="text-muted-foreground text-sm">Sin evaluaciones.</p>
            ) : (
              <ol className="relative space-y-4 border-l pl-5">
                {items.map((e, i) => {
                  const changed = i < items.length - 1 && items[i + 1].isLocal !== e.isLocal;
                  return (
                    <li key={e.id} className="relative">
                      <span
                        className={cn(
                          "border-card absolute top-1 -left-[26px] size-3 rounded-full border-2",
                          e.isLocal ? "bg-success" : "bg-danger",
                        )}
                      />
                      <div className="flex flex-wrap items-center gap-x-2 gap-y-0.5 text-sm">
                        <span className="font-mono">{formatDate(e.referenceDate)}</span>
                        <span className={e.isLocal ? "text-success" : "text-danger"}>
                          {e.isLocal ? "Local" : "No local"}
                        </span>
                        {changed && (
                          <span className="bg-muted rounded px-1.5 py-px text-[10px] font-medium">
                            cambió
                          </span>
                        )}
                        {i === 0 && (
                          <span className="bg-brand/10 text-brand rounded px-1.5 py-px text-[10px] font-medium">
                            vigente
                          </span>
                        )}
                      </div>
                      <p className="text-muted-foreground text-xs">
                        Reglas <span className="font-mono">v{e.rulesVersion}</span> · evaluado{" "}
                        {formatDateTime(e.evaluatedAt)}
                      </p>
                    </li>
                  );
                })}
              </ol>
            )}
          </div>
        );
      })}
    </div>
  );
}
