"use client";

import { Check, Clock, X } from "lucide-react";
import { useState, type ReactNode } from "react";
import { ThinTargetBar } from "@/components/target-bar";
import { Chip } from "@/components/status";
import type { Evaluation, Regime, RuleOutcome } from "@/lib/api/types";
import { formatDate, formatDateTime, parseLocaleNumber } from "@/lib/format";
import { attributeLabel, attributeValue, regimeLabel, regimeSource } from "@/lib/labels";
import { cn } from "@/lib/utils";

function percentOf(outcome: RuleOutcome) {
  if (outcome.unit !== "%") return null;
  const observed = parseLocaleNumber(outcome.observed);
  const required = parseLocaleNumber(outcome.required);
  if (observed === null || required === null) return null;
  return { observed, required };
}

function metricComparison(outcome: RuleOutcome, isPct: boolean): string | null {
  if (!outcome.observed || !outcome.required) return null;
  if (isPct) return `${outcome.observed}% / ${outcome.required}%`;
  if (outcome.required === "Sí") return null;
  return `${outcome.observed} / ${outcome.required}`;
}

/** Latest evaluation per regime (San Juan 2827-M first). */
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

/**
 * Balanced regime comparison: equal-height summary tiles on top to compare both regimes
 * at a glance, paired with a single clean requirement ledger for the selected regime.
 */
export function RegimesView({
  evaluations,
  expiringSoon = false,
  actionForOutcome,
}: {
  evaluations: Evaluation[];
  expiringSoon?: boolean;
  actionForOutcome?: (outcome: RuleOutcome) => ReactNode;
}) {
  const [selected, setSelected] = useState<Regime | null>(null);
  if (evaluations.length === 0) return null;

  const active = evaluations.find((e) => e.regime === selected) ?? evaluations[0];
  const attributes = Object.entries(active.attributes ?? {});

  return (
    <div className="space-y-4">
      {/* Summary tiles: equal height, single clear verdict per regime */}
      <div role="tablist" aria-label="Regímenes evaluados" className="grid gap-3 sm:grid-cols-2">
        {evaluations.map((evaluation) => {
          const isSelected = evaluation.regime === active.regime;
          const passedCount = evaluation.outcomes.filter((o) => o.passed).length;
          const totalCount = evaluation.outcomes.length;
          const amber = evaluation.isLocal && expiringSoon;
          const tone = !evaluation.isLocal ? "danger" : amber ? "warning" : "success";
          const statusLabel = !evaluation.isLocal ? "No cumple" : amber ? "Por vencer" : "Cumple";

          return (
            <button
              key={evaluation.id}
              type="button"
              role="tab"
              aria-selected={isSelected}
              onClick={() => setSelected(evaluation.regime)}
              className={cn(
                "bg-card flex flex-col justify-between gap-3 rounded-xl border p-4 text-left transition-colors",
                isSelected
                  ? "border-foreground/30 ring-brand/20 ring-2"
                  : "hover:bg-muted/40 opacity-85 hover:opacity-100",
              )}
            >
              <div className="flex items-start justify-between gap-3">
                <div className="min-w-0">
                  <span className="block font-medium">{regimeLabel[evaluation.regime]}</span>
                  <span className="text-muted-foreground block text-xs">
                    {regimeSource[evaluation.regime]}
                  </span>
                </div>
                <Chip tone={tone}>
                  {amber ? (
                    <Clock className="size-3" strokeWidth={2} />
                  ) : evaluation.isLocal ? (
                    <Check className="size-3" strokeWidth={2.5} />
                  ) : (
                    <X className="size-3" strokeWidth={2.5} />
                  )}
                  {statusLabel}
                </Chip>
              </div>
              <div className="text-muted-foreground flex items-center justify-between gap-3 text-xs">
                <span>
                  <span className="text-foreground font-mono font-medium">
                    {passedCount}/{totalCount}
                  </span>{" "}
                  {totalCount === 1 ? "requisito cumplido" : "requisitos cumplidos"}
                </span>
                <span className="font-mono">v{evaluation.rulesVersion}</span>
              </div>
            </button>
          );
        })}
      </div>

      {/* Requirement ledger for the active regime */}
      <div
        role="tabpanel"
        aria-label={`Detalle de ${regimeLabel[active.regime]}`}
        className="bg-card overflow-hidden rounded-xl border"
      >
        <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1 border-b px-5 py-3.5">
          <div className="flex flex-wrap items-baseline gap-x-2.5">
            <h2 className="text-sm font-medium">{regimeLabel[active.regime]}</h2>
            <span className="text-muted-foreground text-xs">{regimeSource[active.regime]}</span>
          </div>
          <div className="text-muted-foreground flex flex-wrap gap-x-4 gap-y-1 text-xs">
            <span>
              Referencia{" "}
              <span className="text-foreground font-mono">{formatDate(active.referenceDate)}</span>
            </span>
            <span>Evaluado {formatDateTime(active.evaluatedAt)}</span>
          </div>
        </div>

        <ul className="divide-y">
          {active.outcomes.map((outcome) => {
            const pct = percentOf(outcome);
            const comparison = metricComparison(outcome, pct !== null);
            const action = !outcome.passed ? actionForOutcome?.(outcome) : null;

            return (
              <li key={outcome.rule} className="space-y-2 px-5 py-3.5">
                <div className="flex items-start gap-3">
                  <span
                    className={cn(
                      "mt-0.5 grid size-5 shrink-0 place-items-center rounded-full",
                      outcome.passed ? "bg-success/12 text-success" : "bg-danger/12 text-danger",
                    )}
                    aria-hidden="true"
                  >
                    {outcome.passed ? (
                      <Check className="size-3.5" strokeWidth={2.5} />
                    ) : (
                      <X className="size-3.5" strokeWidth={2.5} />
                    )}
                  </span>

                  <div className="min-w-0 flex-1 space-y-0.5">
                    <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
                      <span className="text-sm font-medium">{outcome.label}</span>
                      {comparison && (
                        <span
                          className={cn(
                            "shrink-0 font-mono text-xs",
                            outcome.passed ? "text-muted-foreground" : "text-danger font-medium",
                          )}
                        >
                          {comparison}
                        </span>
                      )}
                    </div>
                    {!outcome.passed && (
                      <div className="flex flex-wrap items-center justify-between gap-2">
                        <p className="text-muted-foreground text-xs">{outcome.message}</p>
                        {action}
                      </div>
                    )}
                  </div>
                </div>

                {pct && (
                  <div className="pl-8">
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
          <dl className="bg-muted/35 flex flex-wrap gap-x-6 gap-y-1.5 border-t px-5 py-3 text-xs">
            {attributes.map(([key, value]) => (
              <div key={key} className="flex gap-1.5">
                <dt className="text-muted-foreground">{attributeLabel[key] ?? key}</dt>
                <dd className="font-mono">{attributeValue(key, value)}</dd>
              </div>
            ))}
          </dl>
        )}
      </div>
    </div>
  );
}
