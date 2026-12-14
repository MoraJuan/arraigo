"use client";

import { Building2, CircleCheck, LoaderCircle, Plus } from "lucide-react";
import { useState, type FormEvent } from "react";
import { PageHeader, Panel } from "@/components/page-header";
import { CardsSkeleton, EmptyState, ErrorState } from "@/components/states";
import { Chip } from "@/components/status";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useApi } from "@/hooks/use-api";
import { api, errorMessage, unwrap } from "@/lib/api/client";
import type { MiningCompany } from "@/lib/api/types";
import { formatDate, formatNumber } from "@/lib/format";

export default function AdminMiningPage() {
  const companies = useApi("admin:mineras", () => unwrap(api.GET("/api/v1/admin/mineras")));
  const rates = useApi("admin:rates", () => unwrap(api.GET("/api/v1/tipos-cambio")));

  return (
    <div className="space-y-8">
      <PageHeader
        title="Mineras y tipos de cambio"
        description="Alta de compañías mineras, proyectos y cotizaciones USD/ARS para el tablero."
      />

      <div className="grid items-start gap-6 lg:grid-cols-[minmax(0,1.4fr)_minmax(0,1fr)]">
        <section className="space-y-4">
          <div className="flex items-baseline justify-between">
            <h2 className="text-sm font-semibold">Compañías mineras</h2>
            {companies.data && (
              <span className="text-muted-foreground font-mono text-xs">
                {companies.data.length} registradas
              </span>
            )}
          </div>

          <NewCompanyForm onCreated={() => void companies.reload()} />

          {companies.loading ? (
            <CardsSkeleton count={2} className="md:grid-cols-1" />
          ) : companies.error ? (
            <ErrorState message={companies.error} onRetry={companies.reload} />
          ) : !companies.data || companies.data.length === 0 ? (
            <EmptyState
              icon={<Building2 className="size-6" strokeWidth={1.5} />}
              title="No hay compañías mineras"
            />
          ) : (
            <div className="space-y-4">
              {companies.data.map((company) => (
                <CompanyCard
                  key={company.id}
                  company={company}
                  onProjectCreated={() => void companies.reload()}
                />
              ))}
            </div>
          )}
        </section>

        <section className="space-y-4">
          <h2 className="text-sm font-semibold">Tipos de cambio (USD → ARS)</h2>
          <ExchangeRatesPanel
            rates={rates.data}
            loading={rates.loading}
            error={rates.error}
            onRetry={rates.reload}
            onSaved={() => void rates.reload()}
          />
        </section>
      </div>
    </div>
  );
}

function NewCompanyForm({ onCreated }: { onCreated: () => void }) {
  const [open, setOpen] = useState(false);
  const [legalName, setLegalName] = useState("");
  const [cuit, setCuit] = useState("");
  const [adminEmail, setAdminEmail] = useState("");
  const [adminPassword, setAdminPassword] = useState("");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setSaving(true);
    setError(null);
    try {
      await unwrap(
        api.POST("/api/v1/admin/mineras", {
          body: {
            legalName: legalName.trim(),
            cuit: cuit.trim(),
            adminEmail: adminEmail.trim() || null,
            adminPassword: adminPassword || null,
          },
        }),
      );
      setLegalName("");
      setCuit("");
      setAdminEmail("");
      setAdminPassword("");
      setOpen(false);
      onCreated();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setSaving(false);
    }
  }

  if (!open) {
    return (
      <Button variant="outline" size="sm" onClick={() => setOpen(true)}>
        <Plus strokeWidth={1.5} />
        Nueva minera
      </Button>
    );
  }

  return (
    <Panel title="Nueva compañía minera">
      <form onSubmit={onSubmit} className="space-y-4">
        <div className="grid gap-3 sm:grid-cols-2">
          <div className="space-y-1.5">
            <Label htmlFor="mc-name">Razón social</Label>
            <Input
              id="mc-name"
              required
              value={legalName}
              onChange={(e) => setLegalName(e.target.value)}
              placeholder="Minera Los Andes S.A."
            />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="mc-cuit">CUIT</Label>
            <Input
              id="mc-cuit"
              required
              className="font-mono"
              value={cuit}
              onChange={(e) => setCuit(e.target.value)}
              placeholder="30-71234567-8"
            />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="mc-email">Email de usuario inicial (opcional)</Label>
            <Input
              id="mc-email"
              type="email"
              value={adminEmail}
              onChange={(e) => setAdminEmail(e.target.value)}
              placeholder="compras@minera.com"
            />
          </div>
          <div className="space-y-1.5">
            <Label htmlFor="mc-pass">Contraseña inicial</Label>
            <Input
              id="mc-pass"
              type="password"
              minLength={8}
              required={Boolean(adminEmail.trim())}
              value={adminPassword}
              onChange={(e) => setAdminPassword(e.target.value)}
            />
          </div>
        </div>
        {error && <ErrorState message={error} />}
        <div className="flex justify-end gap-2">
          <Button type="button" variant="ghost" size="sm" onClick={() => setOpen(false)}>
            Cancelar
          </Button>
          <Button type="submit" size="sm" disabled={saving}>
            {saving && <LoaderCircle className="animate-spin" strokeWidth={1.5} />}
            Crear minera
          </Button>
        </div>
      </form>
    </Panel>
  );
}

function CompanyCard({
  company,
  onProjectCreated,
}: {
  company: MiningCompany;
  onProjectCreated: () => void;
}) {
  const [adding, setAdding] = useState(false);
  const [name, setName] = useState("");
  const [department, setDepartment] = useState("");
  const [rigiAdhered, setRigiAdhered] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submitProject(event: FormEvent) {
    event.preventDefault();
    setSaving(true);
    setError(null);
    try {
      await unwrap(
        api.POST("/api/v1/admin/mineras/{id}/proyectos", {
          params: { path: { id: company.id } },
          body: { name: name.trim(), department: department.trim(), rigiAdhered },
        }),
      );
      setName("");
      setDepartment("");
      setAdding(false);
      onProjectCreated();
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setSaving(false);
    }
  }

  return (
    <article className="bg-card overflow-hidden rounded-xl border">
      <div className="flex items-center justify-between gap-3 border-b px-5 py-3.5">
        <div className="min-w-0">
          <p className="truncate font-medium">{company.legalName}</p>
          <p className="text-muted-foreground font-mono text-xs">{company.cuit}</p>
        </div>
        <Button variant="outline" size="xs" onClick={() => setAdding((v) => !v)}>
          <Plus strokeWidth={1.5} />
          Proyecto
        </Button>
      </div>

      {company.projects.length === 0 ? (
        <p className="text-muted-foreground px-5 py-4 text-sm">Sin proyectos cargados.</p>
      ) : (
        <ul className="divide-y">
          {company.projects.map((p) => (
            <li key={p.id} className="flex items-center justify-between gap-3 px-5 py-2.5 text-sm">
              <span className="truncate">{p.name}</span>
              <div className="flex shrink-0 items-center gap-2">
                <span className="text-muted-foreground text-xs">{p.department}</span>
                {p.rigiAdhered && <Chip tone="brand">RIGI</Chip>}
              </div>
            </li>
          ))}
        </ul>
      )}

      {adding && (
        <form onSubmit={submitProject} className="bg-muted/30 space-y-3 border-t p-4">
          <div className="grid gap-3 sm:grid-cols-2">
            <Input
              required
              placeholder="Nombre del proyecto"
              value={name}
              onChange={(e) => setName(e.target.value)}
            />
            <Input
              required
              placeholder="Departamento (ej. Iglesia)"
              value={department}
              onChange={(e) => setDepartment(e.target.value)}
            />
          </div>
          <label className="flex items-center gap-2 text-xs">
            <input
              type="checkbox"
              checked={rigiAdhered}
              onChange={(e) => setRigiAdhered(e.target.checked)}
              className="accent-brand size-3.5 rounded"
            />
            Adherido al RIGI
          </label>
          {error && <ErrorState message={error} />}
          <div className="flex justify-end gap-2">
            <Button type="button" variant="ghost" size="xs" onClick={() => setAdding(false)}>
              Cancelar
            </Button>
            <Button type="submit" size="xs" disabled={saving}>
              {saving && <LoaderCircle className="animate-spin" strokeWidth={1.5} />}
              Agregar
            </Button>
          </div>
        </form>
      )}
    </article>
  );
}

function ExchangeRatesPanel({
  rates,
  loading,
  error,
  onRetry,
  onSaved,
}: {
  rates: { id: string; currency: string; effectiveDate: string; rateToArs: number }[] | undefined;
  loading: boolean;
  error: string | null | undefined;
  onRetry: () => void;
  onSaved: () => void;
}) {
  const [date, setDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [rateToArs, setRateToArs] = useState("");
  const [saving, setSaving] = useState(false);
  const [saveError, setSaveError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const numeric = Number(rateToArs);
    if (!Number.isFinite(numeric) || numeric <= 0) return;
    setSaving(true);
    setSaveError(null);
    setSaved(false);
    try {
      await unwrap(
        api.POST("/api/v1/tipos-cambio", {
          body: { currency: "USD", effectiveDate: date, rateToArs: numeric },
        }),
      );
      setRateToArs("");
      setSaved(true);
      onSaved();
    } catch (err) {
      setSaveError(errorMessage(err));
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="bg-card overflow-hidden rounded-xl border">
      <form onSubmit={onSubmit} className="space-y-3 border-b p-4">
        <div className="grid grid-cols-2 gap-3">
          <div className="space-y-1">
            <Label htmlFor="fx-date" className="text-muted-foreground text-xs">
              Vigencia desde
            </Label>
            <Input
              id="fx-date"
              type="date"
              required
              value={date}
              onChange={(e) => setDate(e.target.value)}
            />
          </div>
          <div className="space-y-1">
            <Label htmlFor="fx-rate" className="text-muted-foreground text-xs">
              1 USD en ARS
            </Label>
            <Input
              id="fx-rate"
              type="number"
              step="0.01"
              min="1"
              required
              className="font-mono"
              placeholder="1150"
              value={rateToArs}
              onChange={(e) => setRateToArs(e.target.value)}
            />
          </div>
        </div>
        {saveError && <ErrorState message={saveError} />}
        <div className="flex items-center justify-between">
          {saved ? (
            <span className="text-success inline-flex items-center gap-1 text-xs">
              <CircleCheck className="size-3.5" strokeWidth={1.5} />
              Cotización guardada
            </span>
          ) : (
            <span className="text-muted-foreground text-xs">Aplica a órdenes desde esa fecha</span>
          )}
          <Button type="submit" size="xs" disabled={saving}>
            {saving && <LoaderCircle className="animate-spin" strokeWidth={1.5} />}
            Guardar
          </Button>
        </div>
      </form>

      {loading ? (
        <p className="text-muted-foreground p-4 text-sm">Cargando cotizaciones…</p>
      ) : error ? (
        <div className="p-4">
          <ErrorState message={error} onRetry={onRetry} />
        </div>
      ) : !rates || rates.length === 0 ? (
        <p className="text-muted-foreground p-4 text-sm">No hay tipos de cambio cargados.</p>
      ) : (
        <ul className="max-h-96 divide-y overflow-y-auto text-sm">
          {rates.map((r) => (
            <li key={r.id} className="flex items-center justify-between px-4 py-2.5">
              <span className="text-muted-foreground font-mono text-xs">
                {formatDate(r.effectiveDate)}
              </span>
              <span className="font-mono">
                1 {r.currency} = $ {formatNumber(r.rateToArs)}
              </span>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
