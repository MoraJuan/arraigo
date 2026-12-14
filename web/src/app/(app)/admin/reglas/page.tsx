"use client";

import { BookOpenText, Code2, TriangleAlert } from "lucide-react";
import { useState } from "react";
import { PageHeader } from "@/components/page-header";
import { CardsSkeleton, EmptyState, ErrorState } from "@/components/states";
import { Chip } from "@/components/status";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { useApi } from "@/hooks/use-api";
import { api, unwrap } from "@/lib/api/client";
import type { Regime, RuleSetSummary } from "@/lib/api/types";
import { formatDate } from "@/lib/format";
import { regimeLabel } from "@/lib/labels";
import { cn } from "@/lib/utils";

const REGIMES: Regime[] = ["SanJuan2827M", "Rigi"];

const PARAM_LABELS: Record<string, string> = {
  minResidentEmployeesPct: "Mínimo empleados residentes",
  minLocalCapitalPct: "Mínimo capital sanjuanino",
  minNationalCapitalPct: "Mínimo capital nacional",
  localPurchasesPct: "Meta compras locales SJ",
  localEmploymentPct: "Meta empleo local SJ",
  localGoodsAndWorksPct: "Meta bienes y obras RIGI",
};

function formatParamValue(key: string, value: unknown): string {
  const str = String(value);
  return key.toLowerCase().endsWith("pct") ? `${str}%` : str;
}

export default function RulesPage() {
  const { data, error, loading, reload } = useApi("rules", () => unwrap(api.GET("/api/v1/reglas")));
  const [regime, setRegime] = useState<Regime>("SanJuan2827M");
  const [selectedVersion, setSelectedVersion] = useState<string | null>(null);
  const [showExpressions, setShowExpressions] = useState(false);

  const versions = (data ?? [])
    .filter((r) => r.regime === regime)
    .sort((a, b) => b.validFrom.localeCompare(a.validFrom));

  const current: RuleSetSummary | undefined =
    versions.find((v) => v.version === selectedVersion) ?? versions[0];

  return (
    <div className="space-y-6">
      <PageHeader
        title="Reglas de regímenes"
        description="Versiones vigentes e históricas de cada marco normativo. Las evaluaciones pasadas conservan la versión con la que fueron calculadas."
      />

      {loading ? (
        <CardsSkeleton count={2} className="md:grid-cols-2" />
      ) : error ? (
        <ErrorState message={error} onRetry={reload} />
      ) : !data || data.length === 0 ? (
        <EmptyState
          icon={<BookOpenText className="size-6" strokeWidth={1.5} />}
          title="No hay reglas cargadas"
        />
      ) : (
        <div className="space-y-5">
          {/* Regime switcher */}
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div
              role="tablist"
              aria-label="Régimen"
              className="bg-muted inline-flex rounded-lg p-1"
            >
              {REGIMES.map((r) => (
                <button
                  key={r}
                  type="button"
                  role="tab"
                  aria-selected={regime === r}
                  onClick={() => {
                    setRegime(r);
                    setSelectedVersion(null);
                  }}
                  className={cn(
                    "rounded-md px-3.5 py-1.5 text-sm font-medium transition-colors",
                    regime === r
                      ? "bg-card text-foreground shadow-xs"
                      : "text-muted-foreground hover:text-foreground",
                  )}
                >
                  {regimeLabel[r]}
                </button>
              ))}
            </div>

            {versions.length > 0 && (
              <div className="flex flex-wrap items-center gap-1.5">
                {versions.map((v, idx) => {
                  const active = current?.version === v.version;
                  return (
                    <button
                      key={v.version}
                      type="button"
                      onClick={() => setSelectedVersion(v.version)}
                      className={cn(
                        "rounded-lg border px-2.5 py-1 font-mono text-xs transition-colors",
                        active
                          ? "border-brand/40 bg-brand/10 text-brand font-medium"
                          : "bg-card text-muted-foreground hover:text-foreground",
                      )}
                    >
                      v{v.version}
                      {idx === 0 && " · vigente"}
                    </button>
                  );
                })}
              </div>
            )}
          </div>

          {current && (
            <RuleSetCard
              summary={current}
              showExpressions={showExpressions}
              onToggleExpressions={() => setShowExpressions((v) => !v)}
            />
          )}
        </div>
      )}
    </div>
  );
}

function RuleSetCard({
  summary,
  showExpressions,
  onToggleExpressions,
}: {
  summary: RuleSetSummary;
  showExpressions: boolean;
  onToggleExpressions: () => void;
}) {
  const { data, error, loading, reload } = useApi(
    `rules:${summary.regime}:${summary.version}`,
    () =>
      unwrap(
        api.GET("/api/v1/reglas/{regimen}/{version}", {
          params: { path: { regimen: summary.regime, version: summary.version } },
        }),
      ),
  );
  const toVerify = summary.notes?.toLowerCase().includes("verificar");

  return (
    <div className="bg-card overflow-hidden rounded-xl border">
      <div className="flex flex-col gap-3 border-b px-5 py-4 sm:flex-row sm:items-start sm:justify-between">
        <div className="space-y-1">
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="text-base font-semibold">{summary.source}</h2>
            {toVerify && (
              <Chip tone="warning">
                <TriangleAlert className="size-3" strokeWidth={2} />
                Pendiente de verificación oficial
              </Chip>
            )}
          </div>
          <p className="text-muted-foreground text-xs">
            Vigente desde{" "}
            <span className="text-foreground font-mono">{formatDate(summary.validFrom)}</span>
            {summary.validTo && (
              <>
                {" "}
                hasta{" "}
                <span className="text-foreground font-mono">{formatDate(summary.validTo)}</span>
              </>
            )}{" "}
            · <span className="font-mono">{summary.ruleCount}</span> reglas
          </p>
          {summary.notes && <p className="text-muted-foreground pt-1 text-xs">{summary.notes}</p>}
        </div>

        <Button
          variant="outline"
          size="xs"
          onClick={onToggleExpressions}
          className="shrink-0 self-start"
        >
          <Code2 strokeWidth={1.5} />
          {showExpressions ? "Ocultar expresiones" : "Ver expresiones"}
        </Button>
      </div>

      {loading ? (
        <div className="space-y-2 p-5">
          <Skeleton className="h-4 w-full" />
          <Skeleton className="h-4 w-2/3" />
        </div>
      ) : error || !data ? (
        <div className="p-5">
          <ErrorState message={error ?? "Sin datos."} onRetry={reload} />
        </div>
      ) : (
        <div className="divide-y">
          {(Object.keys(data.parameters ?? {}).length > 0 ||
            Object.keys(data.targets ?? {}).length > 0) && (
            <dl className="bg-muted/25 grid gap-3 px-5 py-4 sm:grid-cols-2 lg:grid-cols-3">
              {[
                ...Object.entries(data.parameters ?? {}),
                ...Object.entries(data.targets ?? {}),
              ].map(([key, value]) => (
                <div key={key} className="space-y-0.5">
                  <dt className="text-muted-foreground text-xs">{PARAM_LABELS[key] ?? key}</dt>
                  <dd className="font-mono text-sm font-semibold">
                    {formatParamValue(key, value)}
                  </dd>
                </div>
              ))}
            </dl>
          )}

          <ol className="divide-y">
            {data.rules.map((rule, index) => (
              <li key={rule.name} className="flex gap-3.5 px-5 py-3.5">
                <span className="text-muted-foreground mt-0.5 w-5 shrink-0 font-mono text-xs">
                  {String(index + 1).padStart(2, "0")}
                </span>
                <div className="min-w-0 flex-1 space-y-1">
                  <p className="text-sm font-medium">{rule.label}</p>
                  {showExpressions && (
                    <code className="bg-muted/60 text-muted-foreground block rounded px-2 py-1 font-mono text-xs break-all">
                      {rule.expression}
                    </code>
                  )}
                </div>
              </li>
            ))}
          </ol>
        </div>
      )}
    </div>
  );
}
