"use client";

import { ArrowRight, FlaskConical, LoaderCircle, RotateCcw } from "lucide-react";
import Link from "next/link";
import { useState, type FormEvent } from "react";
import { PageHeader, Panel } from "@/components/page-header";
import { ErrorState, PageSkeleton } from "@/components/states";
import { Chip, LocalMark } from "@/components/status";
import { ThinTargetBar } from "@/components/target-bar";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { useApi } from "@/hooks/use-api";
import { api, errorMessage, unwrap } from "@/lib/api/client";
import type {
  Regime,
  RuleSetDefinition,
  SimulatedProject,
  SimulationResult,
} from "@/lib/api/types";
import { formatDate, formatMoneyCompact, formatPct } from "@/lib/format";
import { regimeLabel } from "@/lib/labels";
import { cn } from "@/lib/utils";

const REGIMES: Regime[] = ["SanJuan2827M", "Rigi"];

export default function SimulatorPage() {
  const summaries = useApi("rules", () => unwrap(api.GET("/api/v1/reglas")));
  const [regime, setRegime] = useState<Regime>("SanJuan2827M");
  const [version, setVersion] = useState<string | null>(null);
  const [overrides, setOverrides] = useState<Record<string, string>>({});
  const [disabled, setDisabled] = useState<string[]>([]);
  const [result, setResult] = useState<SimulationResult | null>(null);
  const [running, setRunning] = useState(false);
  const [runError, setRunError] = useState<string | null>(null);

  const versions = (summaries.data ?? [])
    .filter((s) => s.regime === regime)
    .sort((a, b) => b.validFrom.localeCompare(a.validFrom));
  const inForce = versions.find((v) => isInForce(v.validFrom, v.validTo)) ?? versions[0];
  const base = versions.find((v) => v.version === version) ?? inForce;

  const inForceSet = useApi(inForce ? `rules:${regime}:${inForce.version}` : null, () =>
    unwrap(
      api.GET("/api/v1/reglas/{regimen}/{version}", {
        params: { path: { regimen: regime, version: inForce!.version } },
      }),
    ),
  );
  const baseSet = useApi(base ? `rules:${regime}:${base.version}` : null, () =>
    unwrap(
      api.GET("/api/v1/reglas/{regimen}/{version}", {
        params: { path: { regimen: regime, version: base!.version } },
      }),
    ),
  );

  function reset(nextRegime: Regime, nextVersion: string | null) {
    setRegime(nextRegime);
    setVersion(nextVersion);
    setOverrides({});
    setDisabled([]);
    setResult(null);
    setRunError(null);
  }

  async function run(event: FormEvent) {
    event.preventDefault();
    if (!baseSet.data) return;
    setRunning(true);
    setRunError(null);
    try {
      const parameters = Object.fromEntries(
        Object.entries(overrides)
          .filter(([, v]) => v.trim() !== "")
          .map(([k, v]) => [k, Number(v.replace(",", "."))]),
      );
      setResult(
        await unwrap(
          api.POST("/api/v1/reglas/simulaciones", {
            body: {
              regime,
              baseVersion: base?.version === inForce?.version ? null : (base?.version ?? null),
              parameters,
              disabledRules: disabled,
            },
          }),
        ),
      );
    } catch (err) {
      setRunError(errorMessage(err));
    } finally {
      setRunning(false);
    }
  }

  if (summaries.loading) return <PageSkeleton />;
  if (summaries.error) return <ErrorState message={summaries.error} onRetry={summaries.reload} />;

  const set = baseSet.data;
  const dirty = Object.keys(overrides).length > 0 || disabled.length > 0 || base !== inForce;

  return (
    <div className="space-y-6">
      <PageHeader
        title="Simulador normativo"
        description="Cambiá un umbral o una regla y mirá a quién afecta antes de que cambie la norma. Se re-evalúa a todos los proveedores con el mismo motor; no se guarda nada."
      />

      <div className="grid items-start gap-5 lg:grid-cols-[22rem_minmax(0,1fr)]">
        <form onSubmit={run} className="bg-card space-y-5 rounded-xl border p-5">
          <div className="space-y-2">
            <p className="text-muted-foreground text-xs font-medium">Régimen</p>
            <div role="tablist" className="bg-muted inline-flex rounded-lg p-1">
              {REGIMES.map((r) => (
                <button
                  key={r}
                  type="button"
                  role="tab"
                  aria-selected={regime === r}
                  onClick={() => reset(r, null)}
                  className={cn(
                    "rounded-md px-3 py-1.5 text-sm font-medium transition-colors",
                    regime === r
                      ? "bg-card text-foreground shadow-xs"
                      : "text-muted-foreground hover:text-foreground",
                  )}
                >
                  {regimeLabel[r]}
                </button>
              ))}
            </div>
          </div>

          <div className="space-y-2">
            <p className="text-muted-foreground text-xs font-medium">Partir de la versión</p>
            <div className="flex flex-wrap gap-1.5">
              {versions.map((v) => (
                <button
                  key={v.version}
                  type="button"
                  onClick={() => reset(regime, v.version)}
                  className={cn(
                    "rounded-lg border px-2.5 py-1 font-mono text-xs transition-colors",
                    base?.version === v.version
                      ? "border-brand/40 bg-brand/10 text-brand font-medium"
                      : "bg-card text-muted-foreground hover:text-foreground",
                  )}
                >
                  v{v.version}
                  {v === inForce && " · vigente"}
                </button>
              ))}
            </div>
            {base && base !== inForce && (
              <p className="text-muted-foreground text-xs">
                Compara la versión vigente contra las reglas de v{base.version}.
              </p>
            )}
          </div>

          {baseSet.error && <ErrorState message={baseSet.error} onRetry={baseSet.reload} />}

          {set && (
            <>
              {Object.keys(set.parameters).length > 0 && (
                <div className="space-y-3">
                  <p className="text-muted-foreground text-xs font-medium">Umbrales</p>
                  {Object.entries(set.parameters).map(([name, value]) => (
                    <ParameterInput
                      key={name}
                      name={name}
                      set={set}
                      baseValue={value}
                      inForceValue={inForceSet.data?.parameters[name]}
                      value={overrides[name] ?? ""}
                      onChange={(v) =>
                        setOverrides((prev) => {
                          const next = { ...prev };
                          if (v === "") delete next[name];
                          else next[name] = v;
                          return next;
                        })
                      }
                    />
                  ))}
                </div>
              )}

              <fieldset className="space-y-2">
                <legend className="text-muted-foreground mb-2 text-xs font-medium">
                  Reglas que se aplican
                </legend>
                {set.rules.map((rule) => (
                  <label key={rule.name} className="flex items-start gap-2.5 text-sm">
                    <input
                      type="checkbox"
                      className="accent-brand mt-0.5 size-4"
                      checked={!disabled.includes(rule.name)}
                      onChange={(e) =>
                        setDisabled((prev) =>
                          e.target.checked
                            ? prev.filter((d) => d !== rule.name)
                            : [...prev, rule.name],
                        )
                      }
                    />
                    <span>{rule.label}</span>
                  </label>
                ))}
              </fieldset>
            </>
          )}

          <div className="flex items-center gap-2 border-t pt-4">
            <Button type="submit" disabled={running || !set}>
              {running ? (
                <LoaderCircle className="animate-spin" strokeWidth={1.5} />
              ) : (
                <FlaskConical strokeWidth={1.5} />
              )}
              Simular
            </Button>
            {dirty && (
              <Button type="button" variant="ghost" size="sm" onClick={() => reset(regime, null)}>
                <RotateCcw strokeWidth={1.5} />
                Volver a lo vigente
              </Button>
            )}
          </div>
          {runError && <ErrorState message={runError} />}
        </form>

        <div className="min-w-0 space-y-5">
          {result ? (
            <Results result={result} />
          ) : (
            <div className="text-muted-foreground rounded-xl border border-dashed p-6 text-sm">
              <p className="text-foreground mb-2 font-medium">Cómo leer el resultado</p>
              <ul className="list-disc space-y-1.5 pl-4">
                <li>
                  Cada proveedor se evalúa dos veces con los mismos documentos: con las reglas
                  vigentes y con el escenario.
                </li>
                <li>
                  El impacto por proyecto usa las órdenes de compra de los últimos 12 meses,
                  convertidas a pesos con el tipo de cambio de cada fecha.
                </li>
                <li>
                  Para aislar el efecto de la regla, las dos columnas usan el estado actual de cada
                  proveedor. El tablero de la minera, en cambio, usa el estado que tenía cada
                  proveedor en la fecha de cada orden, así que sus valores pueden diferir.
                </li>
              </ul>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}

function isInForce(validFrom: string, validTo: string | null) {
  const today = new Date().toISOString().slice(0, 10);
  return validFrom <= today && (!validTo || today <= validTo);
}

function ParameterInput({
  name,
  set,
  baseValue,
  inForceValue,
  value,
  onChange,
}: {
  name: string;
  set: RuleSetDefinition;
  baseValue: number;
  inForceValue: number | undefined;
  value: string;
  onChange: (value: string) => void;
}) {
  const rule = set.rules.find((r) => r.parameter === name);
  const unit = rule?.unit ?? "";
  const id = `param-${name}`;
  return (
    <div className="space-y-1">
      <label htmlFor={id} className="text-sm">
        {rule?.label ?? name}
      </label>
      <div className="flex items-center gap-2">
        <Input
          id={id}
          inputMode="decimal"
          placeholder={String(baseValue)}
          value={value}
          onChange={(e) => onChange(e.target.value)}
          className={cn("h-8 w-24 font-mono", value && "border-brand/50")}
        />
        <span className="text-muted-foreground font-mono text-xs">{unit}</span>
        <span className="text-muted-foreground ml-auto text-xs">
          {inForceValue === undefined
            ? "no se exige hoy"
            : `vigente ${inForceValue.toLocaleString("es-AR")}${unit}`}
        </span>
      </div>
    </div>
  );
}

function Results({ result }: { result: SimulationResult }) {
  const delta = result.localInScenario - result.localInForce;
  const lost = result.changed.filter((c) => c.localInForce && !c.localInScenario);
  const gained = result.changed.filter((c) => !c.localInForce && c.localInScenario);

  return (
    <>
      <div className="grid gap-3 sm:grid-cols-3">
        <Stat
          label={`proveedores locales para ${result.regimeName}`}
          value={
            <>
              {result.localInForce}
              <ArrowRight
                className="text-muted-foreground mx-1.5 inline size-4"
                strokeWidth={1.5}
              />
              {result.localInScenario}
            </>
          }
          note={`de ${result.suppliersEvaluated} evaluados`}
        />
        <Stat
          label="pierden la condición"
          value={String(lost.length)}
          tone={lost.length ? "danger" : undefined}
        />
        <Stat
          label="la ganan"
          value={String(gained.length)}
          tone={gained.length ? "success" : undefined}
          note={delta === 0 && result.changed.length === 0 ? "Nadie cambia de estado" : undefined}
        />
      </div>

      <Panel
        title="Impacto en las compras de cada proyecto"
        actions={
          <span className="text-muted-foreground font-mono text-xs">
            {formatDate(result.ordersFrom)} – {formatDate(result.ordersTo)}
          </span>
        }
        bodyClassName="divide-y"
      >
        {result.projects.length === 0 ? (
          <p className="text-muted-foreground p-5 text-sm">
            No hay proyectos alcanzados por este régimen.
          </p>
        ) : (
          result.projects.map((p) => <ProjectImpact key={p.projectId} project={p} />)
        )}
      </Panel>

      <Panel
        title={`Proveedores que cambian de estado (${result.changed.length})`}
        bodyClassName=""
      >
        {result.changed.length === 0 ? (
          <p className="text-muted-foreground p-5 text-sm">
            Con este escenario ningún proveedor cambia de estado.
          </p>
        ) : (
          <ul className="divide-y">
            {result.changed.map((c) => (
              <li
                key={c.supplierId}
                className="flex flex-col gap-2 px-5 py-3 sm:flex-row sm:items-start"
              >
                <div className="min-w-0 flex-1 space-y-1">
                  <Link
                    href={`/admin/proveedores/${c.supplierId}`}
                    className="text-sm font-medium hover:underline"
                  >
                    {c.name}
                  </Link>
                  {c.reasons.map((r) => (
                    <p key={r} className="text-muted-foreground text-xs">
                      {r}
                    </p>
                  ))}
                </div>
                <div className="flex shrink-0 items-center gap-1.5">
                  <LocalMark value={c.localInForce} label="Hoy" />
                  <ArrowRight className="text-muted-foreground size-3.5" strokeWidth={1.5} />
                  <LocalMark value={c.localInScenario} label="Escenario" />
                </div>
              </li>
            ))}
          </ul>
        )}
      </Panel>

      <Panel title="Proveedores que no cumplen cada regla" bodyClassName="px-5 py-3">
        <table className="w-full text-sm">
          <thead>
            <tr className="text-muted-foreground text-left text-xs">
              <th className="py-2 font-medium">Regla</th>
              <th className="py-2 text-right font-medium">Hoy</th>
              <th className="py-2 text-right font-medium">Escenario</th>
            </tr>
          </thead>
          <tbody className="divide-y">
            {result.rules.map((r) => (
              <tr key={r.rule}>
                <td className="py-2 pr-3">
                  {r.label}
                  {!r.applied && (
                    <Chip className="ml-2" tone="neutral">
                      no se aplica
                    </Chip>
                  )}
                  {r.applied && !r.inForce && (
                    <Chip className="ml-2" tone="brand">
                      regla nueva
                    </Chip>
                  )}
                </td>
                <td className="py-2 text-right font-mono">{r.failingInForce ?? "—"}</td>
                <td
                  className={cn(
                    "py-2 text-right font-mono",
                    (r.failingInScenario ?? 0) > (r.failingInForce ?? 0) && "text-danger",
                    (r.failingInScenario ?? 0) < (r.failingInForce ?? 0) && "text-success",
                  )}
                >
                  {r.failingInScenario ?? "—"}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </Panel>
    </>
  );
}

function ProjectImpact({ project }: { project: SimulatedProject }) {
  const target = project.targetInScenario ?? project.targetInForce ?? 0;
  const delta =
    project.pctInForce !== null && project.pctInScenario !== null
      ? project.pctInScenario - project.pctInForce
      : null;
  return (
    <div className="space-y-3 px-5 py-4">
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <div>
          <p className="text-sm font-medium">{project.projectName}</p>
          <p className="text-muted-foreground text-xs">
            {project.miningCompany} · {project.orders} órdenes ·{" "}
            {formatMoneyCompact(project.totalArs)}
          </p>
        </div>
        {delta !== null && (
          <span
            className={cn(
              "font-mono text-sm font-semibold",
              delta < 0 ? "text-danger" : delta > 0 ? "text-success" : "text-muted-foreground",
            )}
          >
            {delta > 0 ? "+" : ""}
            {delta.toLocaleString("es-AR", { maximumFractionDigits: 2 })} pts
          </span>
        )}
      </div>
      <BarRow label="Hoy" value={project.pctInForce} target={project.targetInForce ?? target} />
      <BarRow label="Escenario" value={project.pctInScenario} target={target} />
    </div>
  );
}

function BarRow({ label, value, target }: { label: string; value: number | null; target: number }) {
  return (
    <div className="grid grid-cols-[4.5rem_minmax(0,1fr)_7rem] items-center gap-3">
      <span className="text-muted-foreground text-xs">{label}</span>
      <ThinTargetBar value={value ?? 0} target={target} passed={(value ?? 0) >= target} />
      <span className="text-right font-mono text-xs">
        {formatPct(value)}
        <span className="text-muted-foreground"> / {formatPct(target, 0)}</span>
      </span>
    </div>
  );
}

function Stat({
  label,
  value,
  note,
  tone,
}: {
  label: string;
  value: React.ReactNode;
  note?: string;
  tone?: "danger" | "success";
}) {
  return (
    <div className="bg-card rounded-xl border p-4">
      <p
        className={cn(
          "font-mono text-2xl font-semibold",
          tone === "danger" && "text-danger",
          tone === "success" && "text-success",
        )}
      >
        {value}
      </p>
      <p className="text-muted-foreground text-xs">{label}</p>
      {note && <p className="text-muted-foreground mt-1 text-[11px]">{note}</p>}
    </div>
  );
}
