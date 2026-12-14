"use client";

import { Radar } from "lucide-react";
import { useState } from "react";
import { PageHeader, Panel } from "@/components/page-header";
import { EmptyState, ErrorState, TableSkeleton } from "@/components/states";
import { SignalsList, signalTone } from "@/components/suppliers/signals-list";
import { Chip } from "@/components/status";
import { useApi } from "@/hooks/use-api";
import { api, unwrap } from "@/lib/api/client";
import type { SignalKind, SignalLevel } from "@/lib/api/types";
import { signalKindLabel, signalLevelLabel } from "@/lib/labels";
import { cn } from "@/lib/utils";

const LEVELS: SignalLevel[] = ["High", "Medium", "Low"];
const KINDS: SignalKind[] = ["SharedEmployees", "SharedSite", "ResidentJump"];

export default function SignalsPage() {
  const { data, error, loading, reload } = useApi("signals", () =>
    unwrap(api.GET("/api/v1/senales")),
  );
  const [kind, setKind] = useState<SignalKind | null>(null);

  const signals = (data ?? []).filter((s) => !kind || s.kind === kind);
  const suppliers = new Set((data ?? []).map((s) => s.supplierId)).size;

  return (
    <div className="space-y-6">
      <PageHeader
        title="Señales a revisar"
        description="Cruces entre los documentos de todos los proveedores. Una señal no cambia ningún veredicto: indica dónde conviene que una persona mire."
      />

      {loading ? (
        <TableSkeleton />
      ) : error ? (
        <ErrorState message={error} onRetry={reload} />
      ) : !data || data.length === 0 ? (
        <EmptyState
          icon={<Radar className="size-6" strokeWidth={1.5} />}
          title="Sin señales"
          description="No hay nóminas, habilitaciones ni historiales que se crucen entre proveedores."
        />
      ) : (
        <>
          <div className="grid gap-3 sm:grid-cols-4">
            <div className="bg-card rounded-xl border p-4">
              <p className="font-mono text-2xl font-semibold">{suppliers}</p>
              <p className="text-muted-foreground text-xs">proveedores con señales</p>
            </div>
            {LEVELS.map((level) => (
              <div key={level} className="bg-card rounded-xl border p-4">
                <p className="font-mono text-2xl font-semibold">
                  {data.filter((s) => s.level === level).length}
                </p>
                <Chip tone={signalTone[level]} className="mt-1">
                  {signalLevelLabel[level]}
                </Chip>
              </div>
            ))}
          </div>

          <div className="flex flex-wrap gap-1.5" role="group" aria-label="Filtrar por tipo">
            {[null, ...KINDS].map((k) => (
              <button
                key={k ?? "all"}
                type="button"
                onClick={() => setKind(k)}
                aria-pressed={kind === k}
                className={cn(
                  "rounded-lg border px-2.5 py-1 text-xs transition-colors",
                  kind === k
                    ? "border-brand/40 bg-brand/10 text-brand font-medium"
                    : "bg-card text-muted-foreground hover:text-foreground",
                )}
              >
                {k ? signalKindLabel[k] : "Todas"} (
                {k ? data.filter((s) => s.kind === k).length : data.length})
              </button>
            ))}
          </div>

          <Panel bodyClassName="">
            <SignalsList signals={signals} showSupplier />
          </Panel>

          <section className="text-muted-foreground grid gap-4 text-xs sm:grid-cols-3">
            <p>
              <strong className="text-foreground font-medium">Personal compartido.</strong> El mismo
              CUIL figura en la DDJJ de nómina de dos empresas. Si una lo declara con domicilio en
              San Juan y la otra no, puede estar inflando el porcentaje de residentes.
            </p>
            <p>
              <strong className="text-foreground font-medium">Domicilio compartido.</strong> Varias
              habilitaciones declaran el mismo establecimiento. Es normal en un parque industrial;
              en una oficina chica puede indicar empresas sin operación real en la provincia.
            </p>
            <p>
              <strong className="text-foreground font-medium">Salto de residentes.</strong> Entre
              dos períodos de nómina el porcentaje de residentes sube y cruza el mínimo legal. Si la
              dotación no cambió, el salto viene de domicilios declarados de nuevo, no de altas.
            </p>
          </section>
        </>
      )}
    </div>
  );
}
