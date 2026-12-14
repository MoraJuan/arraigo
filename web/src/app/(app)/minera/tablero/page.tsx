"use client";

import { Info } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { BreakdownList } from "@/components/dashboard/breakdown-list";
import { IndicatorCard } from "@/components/dashboard/indicator-card";
import { MonthlyChart } from "@/components/dashboard/monthly-chart";
import { PageHeader, Panel } from "@/components/page-header";
import { CardsSkeleton, EmptyState, ErrorState, TableSkeleton } from "@/components/states";
import { Chip, LocalMark } from "@/components/status";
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
import { api, unwrap } from "@/lib/api/client";
import type { Dashboard } from "@/lib/api/types";
import { formatArs, formatDate, formatPct } from "@/lib/format";

const supplierHref = (id: string) => `/minera/proveedores/${id}`;

export default function DashboardPage() {
  const projects = useApi("projects", () => unwrap(api.GET("/api/v1/proyectos")));
  const [selected, setSelected] = useState<string | null>(null);
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");

  const projectId = selected ?? projects.data?.[0]?.id ?? null;
  const dashboard = useApi<Dashboard>(
    projectId ? `dashboard:${projectId}:${from}:${to}` : null,
    () =>
      unwrap(
        api.GET("/api/v1/proyectos/{id}/tablero", {
          params: {
            path: { id: projectId! },
            query: { desde: from || undefined, hasta: to || undefined },
          },
        }),
      ),
    { keepPrevious: true },
  );

  const d = dashboard.data;

  return (
    <>
      <PageHeader
        eyebrow="Tablero de impacto"
        title={d ? d.projectName : "Metas de arraigo provincial"}
        description={
          d ? (
            <>
              Departamento {d.department} · {d.rigiAdhered ? "Adherido al RIGI" : "Sin RIGI"} ·
              Período <span className="font-mono">{formatDate(d.from)}</span> –{" "}
              <span className="font-mono">{formatDate(d.to)}</span>
            </>
          ) : (
            "Cuánto le compra el proyecto a proveedores locales, contra las metas de cada régimen."
          )
        }
      />

      <div className="bg-card mb-6 flex flex-col gap-3 rounded-xl border p-4 sm:flex-row sm:items-end">
        <div className="space-y-1.5 sm:w-72">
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
        {d && d.ruleVersions.length > 0 && (
          <p className="text-muted-foreground text-xs sm:ml-auto sm:text-right">
            Reglas aplicadas
            <span className="mt-1 flex flex-wrap gap-1 sm:justify-end">
              {d.ruleVersions.map((v) => (
                <span
                  key={v}
                  className="bg-muted rounded border px-1.5 py-0.5 font-mono text-[10px]"
                >
                  {v}
                </span>
              ))}
            </span>
          </p>
        )}
      </div>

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
  const { data } = d;
  const notLocalSanJuan = data.bySupplier.filter((s) => !s.isLocalSanJuan);
  const notLocalRigi = data.bySupplier.filter((s) => !s.isLocalRigi);

  return (
    <div className="space-y-6">
      <section className="grid items-start gap-4 lg:grid-cols-3">
        <IndicatorCard
          title="Compras San Juan"
          indicator={data.sanJuan}
          unit="ars"
          laggards={notLocalSanJuan}
          supplierHref={supplierHref}
        />
        {data.rigi ? (
          <IndicatorCard
            title="RIGI · Contratación local"
            indicator={data.rigi}
            unit="ars"
            laggards={notLocalRigi}
            supplierHref={supplierHref}
          />
        ) : (
          <article className="bg-card flex h-full flex-col justify-center gap-2 rounded-xl border border-dashed p-5 text-sm">
            <h3 className="font-semibold">RIGI · Contratación local</h3>
            <p className="text-muted-foreground flex gap-2">
              <Info className="mt-0.5 size-4 shrink-0" strokeWidth={1.5} />
              Este proyecto no adhiere al RIGI, así que no aplica la meta de contratación local
              nacional.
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
          />
        )}
      </Panel>

      <Panel title="Top 5 que más bajan el porcentaje" bodyClassName="p-0">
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
                  className="hover:text-brand min-w-0 flex-1 truncate font-medium"
                >
                  {s.name}
                </Link>
                <div className="flex flex-wrap items-center gap-2 sm:gap-4">
                  <LocalMark value={s.isLocalSanJuan} label="SJ" />
                  {d.rigiAdhered && <LocalMark value={s.isLocalRigi} label="RIGI" />}
                  <span className="font-mono text-sm">{formatArs(s.amount)}</span>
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
          <BreakdownList rows={data.byCategory} />
        </Panel>
        <Panel title="Por departamento del proveedor">
          <BreakdownList rows={data.byDepartment} />
        </Panel>
      </div>
    </div>
  );
}
