"use client";

import { Download, FileSpreadsheet, Info, LoaderCircle } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { BreakdownList } from "@/components/dashboard/breakdown-list";
import { IndicatorCard } from "@/components/dashboard/indicator-card";
import { MonthlyChart } from "@/components/dashboard/monthly-chart";
import { PageHeader, Panel } from "@/components/page-header";
import { CardsSkeleton, EmptyState, ErrorState, TableSkeleton } from "@/components/states";
import { Chip, LocalMark } from "@/components/status";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { useApi } from "@/hooks/use-api";
import { API_URL, api, errorMessage, unwrap } from "@/lib/api/client";
import type { Dashboard } from "@/lib/api/types";
import { formatDate, formatMoney, formatNumber, formatPct } from "@/lib/format";

const supplierHref = (id: string) => `/minera/proveedores/${id}`;

export default function DashboardPage() {
  const projects = useApi("projects", () => unwrap(api.GET("/api/v1/proyectos")));
  const [selected, setSelected] = useState<string | null>(null);
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [currency, setCurrency] = useState<"ARS" | "USD">("ARS");
  const [exporting, setExporting] = useState<"pdf" | "csv" | null>(null);
  const [exportError, setExportError] = useState<string | null>(null);

  const projectId = selected ?? projects.data?.[0]?.id ?? null;
  const dashboard = useApi<Dashboard>(
    projectId ? `dashboard:${projectId}:${from}:${to}:${currency}` : null,
    () =>
      unwrap(
        api.GET("/api/v1/proyectos/{id}/tablero", {
          params: {
            path: { id: projectId! },
            query: { desde: from || undefined, hasta: to || undefined, moneda: currency },
          },
        }),
      ),
    { keepPrevious: true },
  );

  const d = dashboard.data;

  async function downloadExport(format: "pdf" | "csv") {
    if (!projectId) return;
    setExporting(format);
    setExportError(null);
    try {
      const qs = new URLSearchParams({ formato: format, moneda: currency });
      if (from) qs.set("desde", from);
      if (to) qs.set("hasta", to);
      const res = await fetch(`${API_URL}/api/v1/proyectos/${projectId}/tablero/export?${qs}`, {
        credentials: "include",
      });
      if (!res.ok) throw new Error("No pudimos generar el archivo.");
      const blob = await res.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement("a");
      a.href = url;
      a.download = `tablero-${projectId.slice(0, 8)}.${format}`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      setExportError(errorMessage(err));
    } finally {
      setExporting(null);
    }
  }

  return (
    <>
      <PageHeader
        title={d ? d.projectName : "Tablero de impacto"}
        description={
          d ? (
            <>
              {d.department} · {d.rigiAdhered ? "Adherido al RIGI" : "Sin RIGI"} ·{" "}
              <span className="font-mono">{formatDate(d.from)}</span> –{" "}
              <span className="font-mono">{formatDate(d.to)}</span>
              {d.usdToArsRate && (
                <>
                  {" "}
                  · TC <span className="font-mono">1 USD = ${formatNumber(d.usdToArsRate)}</span>
                </>
              )}
            </>
          ) : (
            "Compras locales y empleo provincial contra las metas de cada régimen."
          )
        }
        actions={
          projectId && (
            <>
              <Button
                variant="outline"
                size="sm"
                disabled={exporting !== null}
                onClick={() => void downloadExport("csv")}
              >
                {exporting === "csv" ? (
                  <LoaderCircle className="animate-spin" strokeWidth={1.5} />
                ) : (
                  <FileSpreadsheet strokeWidth={1.5} />
                )}
                CSV
              </Button>
              <Button
                variant="outline"
                size="sm"
                disabled={exporting !== null}
                onClick={() => void downloadExport("pdf")}
              >
                {exporting === "pdf" ? (
                  <LoaderCircle className="animate-spin" strokeWidth={1.5} />
                ) : (
                  <Download strokeWidth={1.5} />
                )}
                PDF
              </Button>
            </>
          )
        }
      />

      <div className="bg-card mb-6 flex flex-col gap-3 rounded-xl border p-4 sm:flex-row sm:flex-wrap sm:items-end">
        <div className="space-y-1.5 sm:w-64">
          <Label htmlFor="project" className="text-muted-foreground text-xs">
            Proyecto
          </Label>
          <Select value={projectId ?? ""} onValueChange={setSelected}>
            <SelectTrigger id="project" className="w-full">
              <SelectValue placeholder={projects.loading ? "Cargando…" : "Elegí un proyecto"} />
            </SelectTrigger>
            <SelectContent>
              {projects.data?.map((p) => (
                <SelectItem key={p.id} value={p.id}>
                  {p.name} {p.rigiAdhered ? "· RIGI" : ""}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>

        <div className="grid grid-cols-2 gap-3">
          <div className="space-y-1.5">
            <Label htmlFor="from" className="text-muted-foreground text-xs">
              Desde
            </Label>
            <Input id="from" type="date" value={from} onChange={(e) => setFrom(e.target.value)} />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="to" className="text-muted-foreground text-xs">
              Hasta
            </Label>
            <Input id="to" type="date" value={to} onChange={(e) => setTo(e.target.value)} />
          </div>
        </div>

        <div className="space-y-1.5 sm:w-28">
          <Label htmlFor="currency" className="text-muted-foreground text-xs">
            Moneda
          </Label>
          <Select value={currency} onValueChange={(v) => setCurrency(v as "ARS" | "USD")}>
            <SelectTrigger id="currency" className="w-full font-mono">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value="ARS">ARS</SelectItem>
              <SelectItem value="USD">USD</SelectItem>
            </SelectContent>
          </Select>
        </div>

        {d && d.ruleVersions.length > 0 && (
          <div className="text-muted-foreground text-xs sm:ml-auto sm:text-right">
            <span>Reglas aplicadas</span>
            <div className="mt-1 flex flex-wrap gap-1 sm:justify-end">
              {d.ruleVersions.map((v) => (
                <span
                  key={v}
                  className="bg-muted rounded border px-1.5 py-0.5 font-mono text-[10px]"
                >
                  {v}
                </span>
              ))}
            </div>
          </div>
        )}
      </div>

      {exportError && <ErrorState message={exportError} className="mb-4" />}
      {projects.error && <ErrorState message={projects.error} onRetry={projects.reload} />}
      {projects.data?.length === 0 && (
        <EmptyState title="No hay proyectos" description="Tu minera todavía no tiene proyectos." />
      )}
      {dashboard.error && !d && <ErrorState message={dashboard.error} onRetry={dashboard.reload} />}

      {(projects.loading || dashboard.loading) && (
        <div className="space-y-6">
          <CardsSkeleton />
          <TableSkeleton rows={5} />
        </div>
      )}

      {d && <DashboardBody d={d} />}
    </>
  );
}

function DashboardBody({ d }: { d: Dashboard }) {
  const { data, currency } = d;
  const notLocalSanJuan = data.bySupplier.filter((s) => !s.isLocalSanJuan);
  const notLocalRigi = data.bySupplier.filter((s) => !s.isLocalRigi);

  return (
    <div className="space-y-6">
      <section className="grid items-start gap-4 lg:grid-cols-3">
        <IndicatorCard
          title="Compras San Juan"
          indicator={data.sanJuan}
          unit="money"
          currency={currency}
          laggards={notLocalSanJuan}
          supplierHref={supplierHref}
        />
        {data.rigi ? (
          <IndicatorCard
            title="RIGI · Bienes y obras"
            indicator={data.rigi}
            unit="money"
            currency={currency}
            laggards={notLocalRigi}
            supplierHref={supplierHref}
          />
        ) : (
          <article className="bg-card flex h-full flex-col justify-center gap-2 rounded-xl border border-dashed p-5 text-sm">
            <h2 className="text-sm font-semibold">RIGI · Bienes y obras</h2>
            <p className="text-muted-foreground flex gap-2 text-xs">
              <Info className="mt-0.5 size-4 shrink-0" strokeWidth={1.5} />
              Este proyecto no adhiere al RIGI.
            </p>
          </article>
        )}
        <IndicatorCard
          title="Empleo local provincial"
          indicator={data.employment}
          unit="people"
          supplierHref={supplierHref}
        />
      </section>

      <Panel title="Evolución mensual">
        {data.monthly.length === 0 ? (
          <p className="text-muted-foreground text-sm">No hay órdenes en el período.</p>
        ) : (
          <MonthlyChart
            points={data.monthly}
            sanJuanTarget={data.sanJuan.target}
            rigiTarget={data.rigi?.target}
            currency={currency}
          />
        )}
      </Panel>

      <Panel title="Proveedores no locales de mayor peso" bodyClassName="p-0">
        {data.topNonLocal.length === 0 ? (
          <p className="text-muted-foreground p-5 text-sm">
            Todas las compras del período fueron a proveedores locales.
          </p>
        ) : (
          <ol className="divide-y">
            {data.topNonLocal.map((s, i) => (
              <li
                key={s.supplierId}
                className="flex flex-col gap-2 px-5 py-3 sm:flex-row sm:items-center sm:gap-4"
              >
                <span className="text-muted-foreground hidden w-5 font-mono text-xs sm:block">
                  {i + 1}
                </span>
                <Link
                  href={supplierHref(s.supplierId)}
                  className="hover:text-brand min-w-0 flex-1 truncate text-sm font-medium"
                >
                  {s.name}
                </Link>
                <div className="flex flex-wrap items-center gap-2 sm:gap-4">
                  <LocalMark value={s.isLocalSanJuan} label="SJ" />
                  {d.rigiAdhered && <LocalMark value={s.isLocalRigi} label="RIGI" />}
                  <span className="font-mono text-sm">{formatMoney(s.amount, currency)}</span>
                  <Chip tone="danger" className="font-mono">
                    −{formatPct(s.sharePct)}
                  </Chip>
                </div>
              </li>
            ))}
          </ol>
        )}
      </Panel>

      <div className="grid gap-6 lg:grid-cols-2">
        <Panel title="Por categoría">
          <BreakdownList rows={data.byCategory} currency={currency} />
        </Panel>
        <Panel title="Por departamento del proveedor">
          <BreakdownList rows={data.byDepartment} currency={currency} />
        </Panel>
      </div>
    </div>
  );
}
