"use client";

import { ChevronDown } from "lucide-react";
import Link from "next/link";
import { LargeTargetBar } from "@/components/target-bar";
import { Collapsible, CollapsibleContent, CollapsibleTrigger } from "@/components/ui/collapsible";
import type { Indicator, SupplierImpact } from "@/lib/api/types";
import { formatMoneyCompact, formatNumber, formatPct } from "@/lib/format";
import { cn } from "@/lib/utils";

export type IndicatorUnit = "money" | "people";

function toneFor(indicator: Indicator): "success" | "warning" | "danger" {
  if (indicator.meetsTarget) return "success";
  if (indicator.value !== null && indicator.target - indicator.value <= 10) return "warning";
  return "danger";
}

export function IndicatorCard({
  title,
  indicator,
  unit,
  currency = "ARS",
  laggards,
  supplierHref,
}: {
  title: string;
  indicator: Indicator;
  unit: IndicatorUnit;
  currency?: string;
  /** Suppliers that pull the indicator down (not local for this regime). */
  laggards?: SupplierImpact[];
  supplierHref: (id: string) => string;
}) {
  const tone = toneFor(indicator);
  const fmt = (n: number) => (unit === "money" ? formatMoneyCompact(n, currency) : formatNumber(n));

  return (
    <article
      className={cn(
        "bg-card flex flex-col rounded-xl border",
        tone === "danger" && "border-danger/30",
        tone === "warning" && "border-warning/40",
      )}
    >
      <div className="space-y-4 p-5">
        <div className="space-y-1">
          <h2 className="text-sm font-semibold">{title}</h2>
          <p className="text-muted-foreground text-xs">
            Meta <span className="font-mono">{formatPct(indicator.target, 0)}</span> · Actual{" "}
            <span
              className={cn(
                "font-mono font-semibold",
                tone === "success" && "text-success",
                tone === "warning" && "text-warning",
                tone === "danger" && "text-danger",
              )}
            >
              {formatPct(indicator.value)}
            </span>
          </p>
        </div>
        <LargeTargetBar value={indicator.value} target={indicator.target} tone={tone} />
        <p className="text-muted-foreground font-mono text-xs">
          {fmt(indicator.numerator)} de {fmt(indicator.denominator)}
          {unit === "people" && " empleados"}
        </p>
        {indicator.note && <p className="text-muted-foreground text-xs">{indicator.note}</p>}
      </div>

      {laggards && laggards.length > 0 && (
        <Collapsible className="mt-auto border-t">
          <CollapsibleTrigger className="group hover:bg-muted/50 flex w-full items-center justify-between px-5 py-3 text-xs font-medium">
            Proveedores que bajan la meta ({laggards.length})
            <ChevronDown
              className="size-4 transition-transform group-data-[state=open]:rotate-180"
              strokeWidth={1.5}
            />
          </CollapsibleTrigger>
          <CollapsibleContent>
            <ul className="max-h-72 divide-y overflow-y-auto border-t text-sm">
              {laggards.map((s) => (
                <li
                  key={s.supplierId}
                  className="flex items-center justify-between gap-3 px-5 py-2"
                >
                  <Link
                    href={supplierHref(s.supplierId)}
                    className="hover:text-brand flex min-w-0 items-center gap-2"
                  >
                    <span className="bg-danger size-1.5 shrink-0 rounded-full" />
                    <span className="truncate">{s.name}</span>
                  </Link>
                  <span className="text-danger shrink-0 font-mono text-xs">
                    −{formatPct(s.sharePct)}
                  </span>
                </li>
              ))}
            </ul>
          </CollapsibleContent>
        </Collapsible>
      )}
    </article>
  );
}
