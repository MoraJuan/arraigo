"use client";

import { ChevronDown } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { Chip, type Tone } from "@/components/status";
import type { RiskSignal, SignalLevel } from "@/lib/api/types";
import { signalKindLabel, signalLevelLabel } from "@/lib/labels";
import { cn } from "@/lib/utils";

export const signalTone: Record<SignalLevel, Tone> = {
  High: "danger",
  Medium: "warning",
  Low: "neutral",
};

/** Signals for review. `showSupplier` adds the supplier name (cross-supplier listing). */
export function SignalsList({
  signals,
  showSupplier = false,
}: {
  signals: RiskSignal[];
  showSupplier?: boolean;
}) {
  return (
    <ul className="divide-y">
      {signals.map((signal, i) => (
        <SignalItem
          key={`${signal.supplierId}-${signal.kind}-${i}`}
          signal={signal}
          showSupplier={showSupplier}
        />
      ))}
    </ul>
  );
}

function SignalItem({ signal, showSupplier }: { signal: RiskSignal; showSupplier: boolean }) {
  const [open, setOpen] = useState(false);

  return (
    <li className="space-y-2 px-5 py-4">
      <div className="flex flex-wrap items-center gap-2">
        <Chip tone={signalTone[signal.level]}>{signalLevelLabel[signal.level]}</Chip>
        <span className="text-muted-foreground text-xs">{signalKindLabel[signal.kind]}</span>
      </div>
      <p className="text-sm font-medium">
        {showSupplier ? (
          <Link href={`/admin/proveedores/${signal.supplierId}`} className="hover:underline">
            {signal.supplierName}
          </Link>
        ) : (
          signal.title
        )}
      </p>
      <p className="text-muted-foreground text-sm">{signal.detail}</p>

      {signal.related.length > 0 && (
        <p className="text-xs">
          <span className="text-muted-foreground">Relacionado con </span>
          {signal.related.map((r, idx) => (
            <span key={r.id}>
              {idx > 0 && ", "}
              <Link href={`/admin/proveedores/${r.id}`} className="text-brand hover:underline">
                {r.name}
              </Link>
            </span>
          ))}
        </p>
      )}

      {signal.evidence.length > 0 && (
        <div>
          <button
            type="button"
            onClick={() => setOpen((v) => !v)}
            aria-expanded={open}
            className="text-muted-foreground hover:text-foreground inline-flex items-center gap-1 text-xs"
          >
            <ChevronDown
              className={cn("size-3.5 transition-transform", open && "rotate-180")}
              strokeWidth={1.75}
            />
            Evidencia ({signal.evidence.length})
          </button>
          {open && (
            <ul className="bg-muted/50 mt-2 space-y-1 rounded-lg px-3 py-2 font-mono text-[11px] leading-relaxed">
              {signal.evidence.map((e) => (
                <li key={e}>{e}</li>
              ))}
            </ul>
          )}
        </div>
      )}
    </li>
  );
}
