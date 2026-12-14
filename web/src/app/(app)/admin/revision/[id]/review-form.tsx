"use client";

import { Check, LoaderCircle, X } from "lucide-react";
import { useState } from "react";
import { LOW_CONFIDENCE } from "@/components/documents/extracted-fields";
import { ErrorState } from "@/components/states";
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
import { Textarea } from "@/components/ui/textarea";
import { api, errorMessage, unwrap } from "@/lib/api/client";
import type { DocumentDetail, DocumentType } from "@/lib/api/types";
import { DERIVED_FIELDS, fieldLabel, iibbLabel, siteTypeLabel } from "@/lib/labels";
import { cn } from "@/lib/utils";

type Kind = "string" | "number" | "boolean" | "json";
type Entry = { name: string; kind: Kind; text: string; wasNull: boolean };

/** Fields whose values are enums: offered as a select instead of free text. */
const ENUM_FIELDS: Record<string, Record<string, string>> = {
  regime: iibbLabel,
  siteType: siteTypeLabel,
};

/** Fallback fields when AI extraction returned nothing, so an admin can complete them manually. */
const EMPTY_TEMPLATE: Record<DocumentType, Record<string, unknown>> = {
  ArcaCertificate: {
    cuit: null,
    legalName: null,
    fiscalProvince: null,
    fiscalDepartment: null,
    fiscalLocality: null,
    activities: [],
    issuedOn: null,
  },
  F931: { employerCuit: null, period: null, employees: 0 },
  PayrollDeclaration: { cuit: null, period: null, employees: [] },
  ArtCertificate: {
    insuredCuit: null,
    insurer: null,
    validFrom: null,
    validTo: null,
    coveredWorkers: 0,
  },
  IibbCertificate: { cuit: null, regime: null, seatJurisdiction: null, issuedOn: null },
  SiteLicense: {
    cuit: null,
    address: null,
    locality: null,
    department: null,
    province: null,
    siteType: null,
    municipality: null,
    expiresOnDate: null,
  },
};

function initialObject(doc: DocumentDetail): Record<string, unknown> {
  if (doc.extractedJson) {
    try {
      const parsed = JSON.parse(doc.extractedJson);
      if (parsed && typeof parsed === "object" && !Array.isArray(parsed)) return parsed;
    } catch {
      // fall back to the rendered fields or empty template
    }
  }
  if (doc.fields.length > 0) return Object.fromEntries(doc.fields.map((f) => [f.name, f.value]));
  return EMPTY_TEMPLATE[doc.type];
}

function toEntries(obj: Record<string, unknown>): Entry[] {
  return Object.entries(obj)
    .filter(([name]) => !DERIVED_FIELDS.has(name))
    .map(([name, value]) => {
      if (value === null || value === undefined)
        return { name, kind: "string", text: "", wasNull: true };
      if (typeof value === "number")
        return { name, kind: "number", text: String(value), wasNull: false };
      if (typeof value === "boolean")
        return { name, kind: "boolean", text: String(value), wasNull: false };
      if (typeof value === "object")
        return { name, kind: "json", text: JSON.stringify(value, null, 2), wasNull: false };
      return { name, kind: "string", text: String(value), wasNull: false };
    });
}

function toValue(entry: Entry): unknown {
  switch (entry.kind) {
    case "number":
      return entry.text.trim() === "" ? null : Number(entry.text.replace(",", "."));
    case "boolean":
      return entry.text === "true";
    case "json":
      return entry.text.trim() === "" ? null : JSON.parse(entry.text);
    default:
      return entry.text.trim() === "" ? null : entry.text;
  }
}

export function ReviewForm({ doc, onDone }: { doc: DocumentDetail; onDone: () => void }) {
  const [entries, setEntries] = useState<Entry[]>(() => toEntries(initialObject(doc)));
  const [rejecting, setRejecting] = useState(false);
  const [reason, setReason] = useState("");
  const [pending, setPending] = useState<"approve" | "reject" | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [jsonErrors, setJsonErrors] = useState<Record<string, boolean>>({});

  const confidence = new Map(doc.fields.map((f) => [f.name, f]));

  function setText(name: string, text: string) {
    setEntries((prev) => prev.map((e) => (e.name === name ? { ...e, text } : e)));
  }

  function buildJson(): string | null {
    const result: Record<string, unknown> = {};
    const invalid: Record<string, boolean> = {};
    for (const entry of entries) {
      try {
        result[entry.name] = toValue(entry);
        if (entry.kind === "number" && Number.isNaN(result[entry.name])) invalid[entry.name] = true;
      } catch {
        invalid[entry.name] = true;
      }
    }
    setJsonErrors(invalid);
    if (Object.keys(invalid).length > 0) {
      setError("Hay campos con formato inválido. Revisá los marcados en rojo.");
      return null;
    }
    return JSON.stringify(result);
  }

  async function submit(approve: boolean) {
    setError(null);
    const extractedJson = buildJson();
    if (extractedJson === null) return;
    if (!approve && !reason.trim()) {
      setError("Indicá el motivo del rechazo.");
      return;
    }
    setPending(approve ? "approve" : "reject");
    try {
      await unwrap(
        api.PUT("/api/v1/revision/documentos/{id}", {
          params: { path: { id: doc.id } },
          body: { extractedJson, approve, rejectReason: approve ? null : reason.trim() },
        }),
      );
      onDone();
    } catch (err) {
      setError(errorMessage(err));
      setPending(null);
    }
  }

  return (
    <div className="space-y-5">
      <section className="space-y-3">
        <h2 className="text-sm font-medium">Campos extraídos · editables</h2>
        {entries.length === 0 && (
          <p className="text-muted-foreground text-sm">La IA no devolvió campos.</p>
        )}
        <div className="space-y-3">
          {entries.map((entry) => {
            const field = confidence.get(entry.name);
            const low =
              field?.confidence !== null &&
              field?.confidence !== undefined &&
              field.confidence < LOW_CONFIDENCE;
            const id = `field-${entry.name}`;
            const enumOptions = ENUM_FIELDS[entry.name];
            return (
              <div
                key={entry.name}
                className={cn(
                  "bg-card space-y-1.5 rounded-lg border p-3",
                  low && "border-warning/40 bg-warning/8",
                  jsonErrors[entry.name] && "border-danger/50",
                )}
              >
                <div className="flex items-center justify-between gap-2">
                  <Label htmlFor={id} className="text-muted-foreground text-xs font-normal">
                    {fieldLabel(entry.name)}
                    <span className="font-mono text-[10px]">({entry.name})</span>
                    {field?.critical && (
                      <span className="bg-muted rounded px-1 py-px text-[10px] font-medium">
                        crítico
                      </span>
                    )}
                  </Label>
                  {field?.confidence !== null && field?.confidence !== undefined && (
                    <span
                      className={cn(
                        "font-mono text-[10px]",
                        low ? "text-warning" : "text-muted-foreground",
                      )}
                    >
                      {low ? "Revisar · " : ""}
                      {Math.round(field.confidence * 100)}%
                    </span>
                  )}
                </div>
                {entry.kind === "json" ? (
                  <Textarea
                    id={id}
                    value={entry.text}
                    onChange={(e) => setText(entry.name, e.target.value)}
                    className="min-h-32 font-mono text-xs"
                    spellCheck={false}
                  />
                ) : entry.kind === "boolean" ? (
                  <Select value={entry.text} onValueChange={(v) => setText(entry.name, v)}>
                    <SelectTrigger id={id} className="w-full">
                      <SelectValue />
                    </SelectTrigger>
                    <SelectContent>
                      <SelectItem value="true">Sí</SelectItem>
                      <SelectItem value="false">No</SelectItem>
                    </SelectContent>
                  </Select>
                ) : enumOptions ? (
                  <Select value={entry.text} onValueChange={(v) => setText(entry.name, v)}>
                    <SelectTrigger id={id} className="w-full font-mono">
                      <SelectValue placeholder="Sin dato" />
                    </SelectTrigger>
                    <SelectContent>
                      {Object.entries(enumOptions).map(([value, label]) => (
                        <SelectItem key={value} value={value}>
                          {label}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                ) : (
                  <Input
                    id={id}
                    value={entry.text}
                    inputMode={entry.kind === "number" ? "decimal" : undefined}
                    placeholder={entry.wasNull ? "Sin dato" : undefined}
                    onChange={(e) => setText(entry.name, e.target.value)}
                    className="font-mono"
                  />
                )}
                {jsonErrors[entry.name] && (
                  <p className="text-danger text-xs">
                    {entry.kind === "json" ? "JSON inválido." : "Número inválido."}
                  </p>
                )}
              </div>
            );
          })}
        </div>
      </section>

      {rejecting && (
        <div className="space-y-2">
          <Label htmlFor="reason">Motivo del rechazo</Label>
          <Textarea
            id="reason"
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            placeholder="Ej.: el documento está ilegible o no corresponde al proveedor."
          />
        </div>
      )}

      {error && <ErrorState message={error} />}

      <div className="bg-card/95 sticky bottom-20 flex flex-wrap justify-end gap-2 rounded-xl border p-3 backdrop-blur md:bottom-4">
        {rejecting ? (
          <>
            <Button variant="ghost" onClick={() => setRejecting(false)} disabled={!!pending}>
              Cancelar
            </Button>
            <Button variant="destructive" onClick={() => submit(false)} disabled={!!pending}>
              {pending === "reject" ? (
                <LoaderCircle className="animate-spin" strokeWidth={1.5} />
              ) : (
                <X strokeWidth={1.5} />
              )}
              Confirmar rechazo
            </Button>
          </>
        ) : (
          <>
            <Button variant="outline" onClick={() => setRejecting(true)} disabled={!!pending}>
              <X strokeWidth={1.5} />
              Rechazar
            </Button>
            <Button onClick={() => submit(true)} disabled={!!pending}>
              {pending === "approve" ? (
                <LoaderCircle className="animate-spin" strokeWidth={1.5} />
              ) : (
                <Check strokeWidth={1.5} />
              )}
              Aprobar con correcciones
            </Button>
          </>
        )}
      </div>
    </div>
  );
}
