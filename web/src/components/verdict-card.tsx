import { Check, X } from "lucide-react";
import { ThinTargetBar } from "@/components/target-bar";
import { VerdictBadge } from "@/components/status";
import type { Evaluation, RuleOutcome } from "@/lib/api/types";
import { formatDate, formatDateTime, parseLocaleNumber } from "@/lib/format";
import { attributeLabel, attributeValue, regimeLabel, regimeSource } from "@/lib/labels";
import { cn } from "@/lib/utils";

/** Percentage rules (unit "%") get a bar comparing observed against required. */
function percentOf(outcome: RuleOutcome) {
  if (outcome.unit !== "%") return null;
  const observed = parseLocaleNumber(outcome.observed);
  const required = parseLocaleNumber(outcome.required);
  if (observed === null || required === null) return null;
  return { observed, required };
}

function observedText(outcome: RuleOutcome, isPct: boolean): string | null {
  if (!outcome.observed || !outcome.required) return null;
  if (isPct) return `${outcome.observed}% de ${outcome.required}%`;
  if (outcome.required === "Sí") return null;
  return `${outcome.observed} de ${outcome.required}`;
}

export function VerdictCard({
  evaluation,
  expiringSoon = false,
  className,
}: {
  evaluation: Evaluation;
  /** Tints the header amber when the supplier complies but has documents about to expire. */
  expiringSoon?: boolean;
  className?: string;
}) {
  const passed = evaluation.isLocal;
  const amber = passed && expiringSoon;
  const attributes = Object.entries(evaluation.attributes ?? {});

  return (
    <article
      className={cn(
        "bg-card overflow-hidden rounded-xl border",
        passed ? (amber ? "border-warning/40" : "border-success/35") : "border-danger/35",
        className,
      )}
    >
      <header
        className={cn(
          "flex items-start justify-between gap-3 border-b px-5 py-3.5",
          passed
            ? amber
              ? "border-warning/30 bg-warning/10"
              : "border-success/25 bg-success/8"
            : "border-danger/25 bg-danger/8",
        )}
      >
        <div className="min-w-0">
          <h3 className="font-semibold">
            {regimeLabel[evaluation.regime]}:{" "}
            <span className={passed ? (amber ? "text-warning" : "text-success") : "text-danger"}>
              {passed ? (amber ? "POR VENCER" : "SÍ") : "NO"}
            </span>
          </h3>
          <p className="text-muted-foreground text-xs">{regimeSource[evaluation.regime]}</p>
        </div>
        <VerdictBadge passed={passed} className="mt-0.5" />
      </header>

      <div className="space-y-4 px-5 py-4">
        <p className="text-sm">{evaluation.summary}</p>
        <ul className="space-y-3">
          {evaluation.outcomes.map((outcome) => {
            const pct = percentOf(outcome);
            const detail = observedText(outcome, pct !== null);
            return (
              <li key={outcome.rule} className="space-y-1.5">
                <div className="flex gap-2 text-sm">
                  {outcome.passed ? (
                    <Check className="text-success mt-0.5 size-4 shrink-0" strokeWidth={2} />
                  ) : (
                    <X className="text-danger mt-0.5 size-4 shrink-0" strokeWidth={2} />
                  )}
                  <div className="min-w-0 flex-1">
                    <span>{outcome.label}</span>
                    {detail && (
                      <>
                        : <span className="font-mono text-[13px]">{detail}</span>
                      </>
                    )}
                    {!outcome.passed && (
                      <p className="text-muted-foreground text-xs">{outcome.message}</p>
                    )}
                  </div>
                </div>
                {pct && (
                  <div className="pl-6">
                    <ThinTargetBar
                      value={pct.observed}
                      target={pct.required}
                      passed={outcome.passed}
                    />
                  </div>
                )}
              </li>
            );
          })}
        </ul>

        {attributes.length > 0 && (
          <dl className="flex flex-wrap gap-x-5 gap-y-1 border-t pt-3 text-xs">
            {attributes.map(([key, value]) => (
              <div key={key} className="flex gap-1.5">
                <dt className="text-muted-foreground">{attributeLabel[key] ?? key}</dt>
                <dd className="font-mono">{attributeValue(key, value)}</dd>
              </div>
            ))}
          </dl>
        )}
      </div>

      <footer className="bg-muted/40 text-muted-foreground flex flex-wrap gap-x-4 gap-y-1 border-t px-5 py-2.5 text-[11px]">
        <span>
          Reglas <span className="text-foreground font-mono">v{evaluation.rulesVersion}</span>
        </span>
        <span>
          Fecha de referencia{" "}
          <span className="text-foreground font-mono">{formatDate(evaluation.referenceDate)}</span>
        </span>
        <span>Evaluado {formatDateTime(evaluation.evaluatedAt)}</span>
      </footer>
    </article>
  );
}

/** Latest evaluation per regime (SanJuan first). */
export function latestByRegime(evaluations: Evaluation[]): Evaluation[] {
  const latest = new Map<string, Evaluation>();
  for (const e of evaluations) {
    const current = latest.get(e.regime);
    if (!current || e.evaluatedAt > current.evaluatedAt) latest.set(e.regime, e);
  }
  return [...latest.values()].sort((a, b) =>
    a.regime === b.regime ? 0 : a.regime === "SanJuan2827M" ? -1 : 1,
  );
}
