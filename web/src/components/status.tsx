import { Check, LoaderCircle, Minus, X } from "lucide-react";
import type { DocumentStatus } from "@/lib/api/types";
import { documentStatusLabel } from "@/lib/labels";
import { cn } from "@/lib/utils";

export type Tone = "success" | "danger" | "warning" | "neutral" | "brand";

const toneClass: Record<Tone, string> = {
  success: "border-success/25 bg-success/10 text-success",
  danger: "border-danger/25 bg-danger/10 text-danger",
  warning: "border-warning/30 bg-warning/12 text-warning",
  neutral: "border-border bg-muted text-muted-foreground",
  brand: "border-brand/25 bg-brand/10 text-brand",
};

export function Chip({
  tone = "neutral",
  children,
  className,
}: {
  tone?: Tone;
  children: React.ReactNode;
  className?: string;
}) {
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-xs font-medium whitespace-nowrap",
        toneClass[tone],
        className,
      )}
    >
      {children}
    </span>
  );
}

const statusTone: Record<DocumentStatus, Tone> = {
  Pending: "neutral",
  Processing: "brand",
  Extracted: "brand",
  Validated: "success",
  Observed: "danger",
  NeedsReview: "warning",
  Rejected: "danger",
};

export const isInFlight = (status: DocumentStatus) =>
  status === "Pending" || status === "Processing" || status === "Extracted";

export function DocumentStatusChip({ status }: { status: DocumentStatus }) {
  return (
    <Chip tone={statusTone[status]}>
      {isInFlight(status) && <LoaderCircle className="size-3 animate-spin" strokeWidth={2} />}
      {status === "Processing" ? "Analizando…" : documentStatusLabel[status]}
    </Chip>
  );
}

/** Solid verdict badge: CUMPLE / NO CUMPLE. */
export function VerdictBadge({ passed, className }: { passed: boolean; className?: string }) {
  return (
    <span
      className={cn(
        "rounded px-1.5 py-0.5 text-[10px] font-bold tracking-wide whitespace-nowrap text-white",
        passed ? "bg-success" : "bg-danger",
        "dark:text-background",
        className,
      )}
    >
      {passed ? "CUMPLE" : "NO CUMPLE"}
    </span>
  );
}

/** Compact local/not-local marker for tables. */
export function LocalMark({ value, label }: { value: boolean | null; label: string }) {
  if (value === null)
    return (
      <Chip tone="neutral">
        <Minus className="size-3" strokeWidth={2} />
        {label}
      </Chip>
    );
  return (
    <Chip tone={value ? "success" : "danger"}>
      {value ? (
        <Check className="size-3" strokeWidth={2.5} />
      ) : (
        <X className="size-3" strokeWidth={2.5} />
      )}
      {label}
    </Chip>
  );
}
