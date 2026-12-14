"use client";

import { BookOpenText, ChevronDown, TriangleAlert } from "lucide-react";
import { PageHeader } from "@/components/page-header";
import { CardsSkeleton, EmptyState, ErrorState } from "@/components/states";
import { Chip } from "@/components/status";
import { Skeleton } from "@/components/ui/skeleton";
import { Collapsible, CollapsibleContent, CollapsibleTrigger } from "@/components/ui/collapsible";
import { useApi } from "@/hooks/use-api";
import { api, unwrap } from "@/lib/api/client";
import type { Regime, RuleSetSummary } from "@/lib/api/types";
import { formatDate } from "@/lib/format";
import { regimeLabel } from "@/lib/labels";

const REGIMES: Regime[] = ["SanJuan2827M", "Rigi"];

export default function RulesPage() {
  const { data, error, loading, reload } = useApi("rules", () => unwrap(api.GET("/api/v1/reglas")));

  return (
    <>
      <PageHeader
        eyebrow="Administración"
        title="Reglas"
        description="Versiones de las reglas de cada régimen. Se aplica la versión vigente a la fecha de referencia y las evaluaciones anteriores nunca se recalculan."
      />
      {loading ? (
        <CardsSkeleton count={2} className="md:grid-cols-1" />
      ) : error ? (
        <ErrorState message={error} onRetry={reload} />
      ) : !data || data.length === 0 ? (
        <EmptyState
          icon={<BookOpenText className="size-6" strokeWidth={1.5} />}
          title="No hay reglas cargadas"
        />
      ) : (
        <div className="space-y-8">
          {REGIMES.map((regime) => {
            const versions = data
              .filter((r) => r.regime === regime)
              .sort((a, b) => b.validFrom.localeCompare(a.validFrom));
            if (versions.length === 0) return null;
            return (
              <section key={regime} className="space-y-3">
                <h2 className="section-title">{regimeLabel[regime]}</h2>
                <div className="space-y-3">
                  {versions.map((v, i) => (
                    <RuleSetItem key={v.version} summary={v} current={i === 0} />
                  ))}
                </div>
              </section>
            );
          })}
        </div>
      )}
    </>
  );
}

function RuleSetItem({ summary, current }: { summary: RuleSetSummary; current: boolean }) {
  const toVerify = summary.notes?.toLowerCase().includes("verificar");
  return (
    <Collapsible className="bg-card overflow-hidden rounded-xl border">
      <CollapsibleTrigger className="group hover:bg-muted/40 flex w-full flex-col gap-2 px-5 py-4 text-left sm:flex-row sm:items-start sm:justify-between">
        <div className="min-w-0 space-y-1">
          <div className="flex flex-wrap items-center gap-2">
            <span className="font-mono text-sm font-semibold">v{summary.version}</span>
            {current && <Chip tone="brand">Última versión</Chip>}
            {toVerify && (
              <Chip tone="warning">
                <TriangleAlert className="size-3" strokeWidth={2} />A verificar
              </Chip>
            )}
          </div>
          <p className="text-sm">{summary.source}</p>
          {summary.notes && <p className="text-muted-foreground text-xs">{summary.notes}</p>}
        </div>
        <div className="text-muted-foreground flex shrink-0 items-center gap-3 text-xs">
          <span>
            Vigente desde <span className="font-mono">{formatDate(summary.validFrom)}</span>
            {summary.validTo && (
              <>
                {" "}
                hasta <span className="font-mono">{formatDate(summary.validTo)}</span>
              </>
            )}
          </span>
          <span className="font-mono">{summary.ruleCount} reglas</span>
          <ChevronDown
            className="size-4 transition-transform group-data-[state=open]:rotate-180"
            strokeWidth={1.5}
          />
        </div>
      </CollapsibleTrigger>
      <CollapsibleContent className="border-t">
        <RuleSetDetail regime={summary.regime} version={summary.version} />
      </CollapsibleContent>
    </Collapsible>
  );
}

function RuleSetDetail({ regime, version }: { regime: Regime; version: string }) {
  const { data, error, loading, reload } = useApi(`rules:${regime}:${version}`, () =>
    unwrap(
      api.GET("/api/v1/reglas/{regimen}/{version}", {
        params: { path: { regimen: regime, version } },
      }),
    ),
  );
  if (loading)
    return (
      <div className="space-y-2 p-5">
        <Skeleton className="h-4 w-full" />
        <Skeleton className="h-4 w-2/3" />
      </div>
    );
  if (error || !data)
    return (
      <div className="p-5">
        <ErrorState message={error ?? "Sin datos."} onRetry={reload} />
      </div>
    );

  const parameters = Object.entries(data.parameters ?? {});
  const targets = Object.entries(data.targets ?? {});
  return (
    <div className="space-y-4 p-5">
      {(parameters.length > 0 || targets.length > 0) && (
        <dl className="flex flex-wrap gap-2">
          {[...parameters, ...targets].map(([key, value]) => (
            <div key={key} className="bg-muted/50 rounded-md border px-2 py-1 text-xs">
              <dt className="text-muted-foreground inline">{key} </dt>
              <dd className="inline font-mono">{String(value)}</dd>
            </div>
          ))}
        </dl>
      )}
      <ul className="divide-y rounded-lg border">
        {data.rules.map((rule) => (
          <li key={rule.name} className="space-y-1 px-4 py-3">
            <p className="text-sm font-medium">{rule.label}</p>
            <code className="text-muted-foreground block font-mono text-xs break-all">
              {rule.expression}
            </code>
          </li>
        ))}
      </ul>
    </div>
  );
}
