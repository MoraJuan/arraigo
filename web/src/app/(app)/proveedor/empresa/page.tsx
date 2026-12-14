"use client";

import { CircleCheck, LoaderCircle } from "lucide-react";
import { useState, type FormEvent } from "react";
import { PageHeader, Panel } from "@/components/page-header";
import { ErrorState, PageSkeleton } from "@/components/states";
import { Chip } from "@/components/status";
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
import { api, errorMessage, unwrap } from "@/lib/api/client";
import type {
  Address,
  IibbJurisdiction,
  SiteType,
  SupplierCategory,
  SupplierProfile,
  UpdateSupplierProfile,
} from "@/lib/api/types";
import { formatCuit } from "@/lib/format";
import { categoryLabel, iibbLabel, reprominLabel, siteTypeLabel } from "@/lib/labels";

const emptyAddress: Address = { province: "", department: "", locality: "" };

function toForm(profile: SupplierProfile): UpdateSupplierProfile {
  return {
    legalName: profile.legalName,
    fiscalAddress: profile.fiscalAddress ?? { ...emptyAddress },
    operationalAddress: profile.operationalAddress ?? { ...emptyAddress },
    operationalSiteType: profile.operationalSiteType,
    iibbJurisdiction: profile.iibbJurisdiction,
    category: profile.category,
    localCapitalPct: profile.localCapitalPct,
    nationalCapitalPct: profile.nationalCapitalPct,
  };
}

const isEmpty = (a: Address | null) => !a || (!a.province && !a.department && !a.locality);

export default function MyCompanyPage() {
  const { data, error, loading, reload } = useApi("me:profile", () =>
    unwrap(api.GET("/api/v1/me/proveedor")),
  );

  if (loading) return <PageSkeleton />;
  if (error || !data) return <ErrorState message={error ?? "Sin datos."} onRetry={reload} />;
  return <CompanyForm key={data.id} profile={data} onSaved={reload} />;
}

function CompanyForm({
  profile,
  onSaved,
}: {
  profile: SupplierProfile;
  onSaved: () => Promise<void>;
}) {
  const [form, setForm] = useState<UpdateSupplierProfile>(() => toForm(profile));
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [saved, setSaved] = useState(false);

  const update = (patch: Partial<UpdateSupplierProfile>) => {
    setSaved(false);
    setForm((prev) => ({ ...prev, ...patch }));
  };

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setSaving(true);
    setError(null);
    try {
      const body: UpdateSupplierProfile = {
        ...form,
        fiscalAddress: isEmpty(form.fiscalAddress) ? null : form.fiscalAddress,
        operationalAddress: isEmpty(form.operationalAddress) ? null : form.operationalAddress,
      };
      await unwrap(api.PUT("/api/v1/me/proveedor", { body }));
      await onSaved();
      setSaved(true);
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setSaving(false);
    }
  }

  const reprominTone =
    profile.reprominStatus === "Registered"
      ? "success"
      : profile.reprominStatus === "Unknown"
        ? "neutral"
        : "danger";

  return (
    <form onSubmit={onSubmit}>
      <PageHeader
        eyebrow="Empresa"
        title={profile.legalName}
        description={
          <>
            CUIT <span className="text-foreground font-mono">{formatCuit(profile.cuit)}</span>
          </>
        }
        actions={
          <>
            <span className="text-muted-foreground text-xs">RE.PRO.MIN.</span>
            <Chip tone={reprominTone}>{reprominLabel[profile.reprominStatus]}</Chip>
          </>
        }
      />

      <div className="grid gap-5 lg:grid-cols-2">
        <Panel title="Datos generales">
          <div className="space-y-4">
            <Field label="Razón social" id="legalName">
              <Input
                id="legalName"
                required
                value={form.legalName}
                onChange={(e) => update({ legalName: e.target.value })}
              />
            </Field>
            <Field label="Categoría" id="category">
              <EnumSelect
                id="category"
                value={form.category}
                options={categoryLabel}
                placeholder="Elegí una categoría"
                onChange={(category) => update({ category: category as SupplierCategory })}
              />
            </Field>
            <Field label="Ingresos Brutos" id="iibb">
              <EnumSelect
                id="iibb"
                value={form.iibbJurisdiction}
                options={iibbLabel}
                placeholder="Elegí la jurisdicción"
                onChange={(iibb) => update({ iibbJurisdiction: iibb as IibbJurisdiction })}
              />
            </Field>
            <div className="grid gap-4 sm:grid-cols-2">
              <Field label="Capital sanjuanino (%)" id="localCapital">
                <PercentInput
                  id="localCapital"
                  value={form.localCapitalPct}
                  onChange={(localCapitalPct) => update({ localCapitalPct })}
                />
              </Field>
              <Field label="Capital nacional (%)" id="nationalCapital">
                <PercentInput
                  id="nationalCapital"
                  value={form.nationalCapitalPct}
                  onChange={(nationalCapitalPct) => update({ nationalCapitalPct })}
                />
              </Field>
            </div>
          </div>
        </Panel>

        <div className="space-y-5">
          <Panel title="Domicilio fiscal">
            <AddressFields
              prefix="fiscal"
              value={form.fiscalAddress ?? emptyAddress}
              onChange={(fiscalAddress) => update({ fiscalAddress })}
            />
          </Panel>
          <Panel title="Domicilio operativo">
            <div className="space-y-4">
              <AddressFields
                prefix="operational"
                value={form.operationalAddress ?? emptyAddress}
                onChange={(operationalAddress) => update({ operationalAddress })}
              />
              <Field label="Tipo de establecimiento" id="siteType">
                <EnumSelect
                  id="siteType"
                  value={form.operationalSiteType}
                  options={siteTypeLabel}
                  onChange={(siteType) => update({ operationalSiteType: siteType as SiteType })}
                />
              </Field>
            </div>
          </Panel>
        </div>
      </div>

      <div className="bg-card/95 sticky bottom-20 mt-6 flex flex-col items-stretch gap-3 rounded-xl border p-3 backdrop-blur sm:flex-row sm:items-center sm:justify-end md:bottom-4">
        {error && <ErrorState message={error} className="flex-1" />}
        {saved && (
          <span className="text-success inline-flex items-center gap-1.5 text-sm">
            <CircleCheck className="size-4" strokeWidth={1.5} />
            Cambios guardados
          </span>
        )}
        <Button type="submit" disabled={saving}>
          {saving && <LoaderCircle className="animate-spin" strokeWidth={1.5} />}
          Guardar cambios
        </Button>
      </div>
    </form>
  );
}

function Field({ label, id, children }: { label: string; id: string; children: React.ReactNode }) {
  return (
    <div className="space-y-2">
      <Label htmlFor={id}>{label}</Label>
      {children}
    </div>
  );
}

function AddressFields({
  prefix,
  value,
  onChange,
}: {
  prefix: string;
  value: Address;
  onChange: (value: Address) => void;
}) {
  const fields: { key: keyof Address; label: string }[] = [
    { key: "province", label: "Provincia" },
    { key: "department", label: "Departamento" },
    { key: "locality", label: "Localidad" },
  ];
  return (
    <div className="grid gap-4 sm:grid-cols-3">
      {fields.map(({ key, label }) => (
        <Field key={key} label={label} id={`${prefix}-${key}`}>
          <Input
            id={`${prefix}-${key}`}
            value={value[key]}
            onChange={(e) => onChange({ ...value, [key]: e.target.value })}
          />
        </Field>
      ))}
    </div>
  );
}

function EnumSelect<T extends string>({
  id,
  value,
  options,
  placeholder,
  onChange,
}: {
  id: string;
  value: T | null;
  options: Record<T, string>;
  placeholder?: string;
  onChange: (value: T) => void;
}) {
  return (
    <Select value={value ?? ""} onValueChange={(v) => onChange(v as T)}>
      <SelectTrigger id={id} className="w-full">
        <SelectValue placeholder={placeholder} />
      </SelectTrigger>
      <SelectContent>
        {(Object.entries(options) as [T, string][]).map(([key, label]) => (
          <SelectItem key={key} value={key}>
            {label}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
}

function PercentInput({
  id,
  value,
  onChange,
}: {
  id: string;
  value: number;
  onChange: (value: number) => void;
}) {
  return (
    <Input
      id={id}
      type="number"
      min={0}
      max={100}
      step="0.01"
      required
      className="font-mono"
      value={Number.isFinite(value) ? value : ""}
      onChange={(e) => onChange(e.target.value === "" ? 0 : Number(e.target.value))}
    />
  );
}
