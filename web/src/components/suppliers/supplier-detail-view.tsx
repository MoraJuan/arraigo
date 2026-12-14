"use client";

import { ArrowLeft, LoaderCircle, RefreshCw } from "lucide-react";
import Link from "next/link";
import { useState, type FormEvent } from "react";
import { DocumentsTable } from "@/components/documents/documents-table";
import { FindingsList } from "@/components/findings-list";
import { Panel } from "@/components/page-header";
import { ErrorState, PageSkeleton } from "@/components/states";
import { Chip, LocalMark } from "@/components/status";
import { EvaluationTimeline } from "@/components/suppliers/evaluation-timeline";
import { GapPanel } from "@/components/suppliers/gap-panel";
import { SignalsList } from "@/components/suppliers/signals-list";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { RegimesView, latestByRegime } from "@/components/verdict-card";
import { useApi } from "@/hooks/use-api";
import { api, errorMessage, unwrap } from "@/lib/api/client";
import type { Address, PayrollSnapshot, ReprominStatus, SupplierProfile } from "@/lib/api/types";
import { formatCuit, formatPct } from "@/lib/format";
import { categoryLabel, iibbLabel, reprominLabel, siteTypeLabel } from "@/lib/labels";
import { useSession } from "@/lib/session";

export function SupplierDetailView({ id, base }: { id: string; base: "minera" | "admin" }) {
  const session = useSession();
  const { data, error, loading, reload } = useApi(`supplier:${id}`, () =>
    unwrap(api.GET("/api/v1/proveedores/{id}", { params: { path: { id } } })),
  );
  const isAdmin = session?.role === "Admin";
  const gap = useApi(`supplier:${id}:gap`, () =>
    unwrap(api.GET("/api/v1/proveedores/{id}/brecha", { params: { path: { id } } })),
  );
  const signals = useApi(isAdmin ? `supplier:${id}:signals` : null, () =>
    unwrap(api.GET("/api/v1/proveedores/{id}/senales", { params: { path: { id } } })),
  );
  const [reevaluating, setReevaluating] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);

  if (loading) return <PageSkeleton />;
  if (error && !data) return <ErrorState message={error} onRetry={reload} />;
  if (!data) return null;

  const { profile, documents, findings, latestPayroll, evaluations } = data;
  const latest = latestByRegime(evaluations);
  const sj = latest.find((e) => e.regime === "SanJuan2827M");
  const rigi = latest.find((e) => e.regime === "Rigi");
  const expiringSoon = findings.some((f) => f.code === "DOC_POR_VENCER");

  async function reevaluate() {
    setReevaluating(true);
    setActionError(null);
    try {
      await unwrap(api.POST("/api/v1/proveedores/{id}/reevaluar", { params: { path: { id } } }));
      await Promise.all([reload(), gap.reload()]);
    } catch (err) {
      setActionError(errorMessage(err));
    } finally {
      setReevaluating(false);
    }
  }

  return (
    <div className="space-y-6">
      <div className="space-y-3">
        <Link
          href={`/${base}/proveedores`}
          className="text-muted-foreground hover:text-foreground inline-flex items-center gap-1 text-sm"
        >
          <ArrowLeft className="size-4" strokeWidth={1.5} />
          Proveedores
        </Link>
        <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
          <div className="space-y-0.5">
            <h1 className="text-xl font-semibold tracking-tight sm:text-2xl">
              {profile.legalName}
            </h1>
            <p className="text-muted-foreground text-sm">
              CUIT <span className="text-foreground font-mono">{formatCuit(profile.cuit)}</span>
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <LocalMark value={sj?.isLocal ?? null} label="Local SJ" />
            <LocalMark value={rigi?.isLocal ?? null} label="RIGI" />
            {isAdmin && (
              <Button variant="outline" size="sm" onClick={reevaluate} disabled={reevaluating}>
                {reevaluating ? (
                  <LoaderCircle className="animate-spin" strokeWidth={1.5} />
                ) : (
                  <RefreshCw strokeWidth={1.5} />
                )}
                Re-evaluar
              </Button>
            )}
          </div>
        </div>
        {actionError && <ErrorState message={actionError} />}
      </div>

      {latest.length > 0 ? (
        <RegimesView evaluations={latest} expiringSoon={expiringSoon} />
      ) : (
        <p className="text-muted-foreground rounded-xl border border-dashed p-5 text-sm">
          Este proveedor todavía no tiene evaluaciones.
        </p>
      )}

      {gap.data && <GapPanel gaps={gap.data} audience="buyer" />}

      {signals.data && signals.data.length > 0 && (
        <Panel title={`Señales a revisar (${signals.data.length})`} bodyClassName="">
          <SignalsList signals={signals.data} />
        </Panel>
      )}

      <div className="grid items-start gap-5 lg:grid-cols-3">
        <ProfilePanel
          profile={profile}
          canEditRepromin={isAdmin}
          onReprominUpdated={() => void Promise.all([reload(), gap.reload()])}
        />
        <PayrollPanel payroll={latestPayroll} />
        <Panel title={`Validaciones (${findings.length})`}>
          <FindingsList findings={findings} />
        </Panel>
      </div>

      <section className="space-y-3">
        <h2 className="text-sm font-medium">Documentos ({documents.length})</h2>
        {documents.length === 0 ? (
          <p className="text-muted-foreground text-sm">El proveedor no subió documentos.</p>
        ) : (
          <DocumentsTable
            documents={[...documents].sort((a, b) => b.uploadedAt.localeCompare(a.uploadedAt))}
            hrefFor={(docId) => `/${base}/documentos/${docId}`}
          />
        )}
      </section>

      <Panel title="Historial de evaluaciones">
        <EvaluationTimeline evaluations={evaluations} />
      </Panel>
    </div>
  );
}

function formatAddress(a: Address | null) {
  if (!a) return "—";
  return [a.locality, a.department, a.province].filter(Boolean).join(", ") || "—";
}

function ProfilePanel({
  profile,
  canEditRepromin,
  onReprominUpdated,
}: {
  profile: SupplierProfile;
  canEditRepromin: boolean;
  onReprominUpdated: () => void;
}) {
  const [editing, setEditing] = useState(false);
  const [status, setStatus] = useState<ReprominStatus>(profile.reprominStatus);
  const [validUntil, setValidUntil] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function saveRepromin(event: FormEvent) {
    event.preventDefault();
    setSaving(true);
    setError(null);
    try {
      await unwrap(
        api.PUT("/api/v1/proveedores/{id}/repromin", {
          params: { path: { id: profile.id } },
          body: { status, validUntil: validUntil || null },
        }),
      );
      setEditing(false);
      onReprominUpdated();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setSaving(false);
    }
  }

  const rows: [string, React.ReactNode][] = [
    ["Domicilio fiscal", formatAddress(profile.fiscalAddress)],
    ["Domicilio operativo", formatAddress(profile.operationalAddress)],
    ["Establecimiento", siteTypeLabel[profile.operationalSiteType]],
    ["Ingresos Brutos", profile.iibbJurisdiction ? iibbLabel[profile.iibbJurisdiction] : "—"],
    ["Categoría", profile.category ? categoryLabel[profile.category] : "—"],
    [
      "Capital sanjuanino",
      <span key="l" className="font-mono">
        {formatPct(profile.localCapitalPct)}
      </span>,
    ],
    [
      "Capital nacional",
      <span key="n" className="font-mono">
        {formatPct(profile.nationalCapitalPct)}
      </span>,
    ],
    [
      "RE.PRO.MIN.",
      <div key="r" className="flex items-center justify-end gap-2">
        <Chip
          tone={
            profile.reprominStatus === "Registered"
              ? "success"
              : profile.reprominStatus === "Unknown"
                ? "neutral"
                : "danger"
          }
        >
          {reprominLabel[profile.reprominStatus]}
        </Chip>
        {canEditRepromin && (
          <button
            type="button"
            onClick={() => {
              setStatus(profile.reprominStatus);
              setEditing((v) => !v);
            }}
            className="text-brand text-xs hover:underline"
          >
            {editing ? "Cerrar" : "Editar"}
          </button>
        )}
      </div>,
    ],
  ];

  return (
    <Panel title="Datos de la empresa">
      <dl className="space-y-2.5 text-sm">
        {rows.map(([label, value]) => (
          <div key={label} className="flex justify-between gap-4">
            <dt className="text-muted-foreground shrink-0">{label}</dt>
            <dd className="text-right">{value}</dd>
          </div>
        ))}
      </dl>

      {editing && (
        <form onSubmit={saveRepromin} className="mt-4 space-y-2.5 border-t pt-3">
          <div className="grid gap-2">
            <Select value={status} onValueChange={(v) => setStatus(v as ReprominStatus)}>
              <SelectTrigger aria-label="Estado RE.PRO.MIN." className="h-8 w-full text-xs">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                <SelectItem value="Registered">Inscripto</SelectItem>
                <SelectItem value="NotRegistered">No inscripto</SelectItem>
                <SelectItem value="Expired">Vencido</SelectItem>
              </SelectContent>
            </Select>
            <Input
              type="date"
              aria-label="Vigencia hasta"
              value={validUntil}
              onChange={(e) => setValidUntil(e.target.value)}
              className="h-8 text-xs"
            />
          </div>
          {error && <p className="text-danger text-xs">{error}</p>}
          <div className="flex justify-end">
            <Button type="submit" size="xs" disabled={saving}>
              {saving && <LoaderCircle className="animate-spin" strokeWidth={1.5} />}
              Actualizar y re-evaluar
            </Button>
          </div>
        </form>
      )}
    </Panel>
  );
}

function PayrollPanel({ payroll }: { payroll: PayrollSnapshot | null }) {
  if (!payroll)
    return (
      <Panel title="Nómina">
        <p className="text-muted-foreground text-sm">Sin DDJJ de nómina procesada.</p>
      </Panel>
    );
  const departments = Object.entries(payroll.employeesByDepartment).sort((a, b) => b[1] - a[1]);
  const max = Math.max(1, ...departments.map(([, n]) => n));
  return (
    <Panel
      title="Nómina"
      actions={<span className="text-muted-foreground font-mono text-xs">{payroll.period}</span>}
    >
      <div className="space-y-4">
        <div className="grid grid-cols-3 gap-2.5 text-center">
          <Stat label="Empleados" value={String(payroll.totalEmployees)} />
          <Stat label="Residentes SJ" value={String(payroll.residentsInSanJuan)} />
          <Stat label="% residentes" value={formatPct(payroll.residentPct)} />
        </div>
        {departments.length > 0 && (
          <ul className="space-y-2">
            {departments.map(([dept, count]) => (
              <li key={dept} className="grid grid-cols-[minmax(0,1fr)_2rem] items-center gap-3">
                <div className="space-y-1">
                  <span className="block truncate text-xs">{dept}</span>
                  <div className="bg-track h-1.5 rounded-full">
                    <div
                      className="bg-brand/70 h-full rounded-full"
                      style={{ width: `${(count / max) * 100}%` }}
                    />
                  </div>
                </div>
                <span className="text-right font-mono text-xs">{count}</span>
              </li>
            ))}
          </ul>
        )}
      </div>
    </Panel>
  );
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="bg-muted/60 rounded-lg px-2 py-2.5">
      <p className="font-mono text-base font-semibold">{value}</p>
      <p className="text-muted-foreground text-[11px]">{label}</p>
    </div>
  );
}
