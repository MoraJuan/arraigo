import { Check, LoaderCircle, TriangleAlert } from "lucide-react";
import { Skeleton } from "@/components/ui/skeleton";
import type { ExtractedField } from "@/lib/api/types";
import { DERIVED_FIELDS, fieldLabel, fieldValueLabel } from "@/lib/labels";
import { cn } from "@/lib/utils";

export const LOW_CONFIDENCE = 0.8;

function prettyValue(name: string, value: string | null): string {
  if (value === null || value === "") return "Sin dato";
  value = fieldValueLabel(name, value);
  const trimmed = value.trim();
  if (trimmed.startsWith("[") || trimmed.startsWith("{")) {
    try {
      const parsed = JSON.parse(trimmed);
      if (Array.isArray(parsed) && parsed.every((x) => typeof x !== "object"))
        return parsed.join(", ");
      return JSON.stringify(parsed, null, 2);
    } catch {
      return value;
    }
  }
  return value;
}

export function ExtractedFields({
  fields,
  analyzing,
}: {
  fields: ExtractedField[];
  analyzing: boolean;
}) {
  if (fields.length === 0) {
    if (!analyzing)
      return <p className="text-muted-foreground text-sm">No hay campos extraídos.</p>;
    return (
      <div className="space-y-3">
        {Array.from({ length: 4 }, (_, i) => (
          <div key={i} className="bg-card space-y-2 rounded-lg border p-3">
            <Skeleton className="h-3 w-24" />
            <Skeleton className="h-4 w-2/3" />
            <span className="text-muted-foreground inline-flex items-center gap-1 text-xs">
              <LoaderCircle className="size-3 animate-spin" strokeWidth={2} />
              Analizando…
            </span>
          </div>
        ))}
      </div>
    );
  }

  return (
    <ul className="space-y-2.5">
      {fields
        .filter((field) => !DERIVED_FIELDS.has(field.name))
        .map((field) => {
          const low = field.confidence !== null && field.confidence < LOW_CONFIDENCE;
          const value = prettyValue(field.name, field.value);
          return (
            <li
              key={field.name}
              className={cn(
                "bg-card rounded-lg border p-3",
                low && "border-warning/40 bg-warning/8",
              )}
            >
              <div className="flex items-center justify-between gap-2">
                <span className="text-muted-foreground text-xs">
                  {fieldLabel(field.name)}
                  {field.critical && (
                    <span className="bg-muted ml-1.5 rounded px-1 py-px text-[10px] font-medium">
                      crítico
                    </span>
                  )}
                </span>
                {field.confidence !== null && (
                  <span
                    className="text-muted-foreground font-mono text-[10px]"
                    title="Confianza de la extracción"
                  >
                    {Math.round(field.confidence * 100)}%
                  </span>
                )}
              </div>
              <p
                className={cn(
                  "mt-1 font-mono text-sm break-words whitespace-pre-wrap",
                  field.value === null && "text-muted-foreground",
                )}
              >
                {value}
              </p>
              <p
                className={cn(
                  "mt-1.5 inline-flex items-center gap-1 text-xs",
                  low ? "text-warning" : "text-success",
                )}
              >
                {low ? (
                  <>
                    <TriangleAlert className="size-3" strokeWidth={2} /> Revisar
                  </>
                ) : (
                  <>
                    <Check className="size-3" strokeWidth={2.5} /> Extraído
                  </>
                )}
              </p>
            </li>
          );
        })}
    </ul>
  );
}
