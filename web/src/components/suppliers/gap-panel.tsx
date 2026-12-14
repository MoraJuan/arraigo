"use client";

import { ArrowRight, Check, X } from "lucide-react";
import Link from "next/link";
import { Panel } from "@/components/page-header";
import { Chip, type Tone } from "@/components/status";
import type { EvidenceState, RegimeGap, RuleGap } from "@/lib/api/types";
import { formatDate } from "@/lib/format";
import { evidenceLabel } from "@/lib/labels";

const evidenceTone: Record<EvidenceState, Tone> = {
  Valid: "success",
  Missing: "danger",
  Expired: "danger",
  InProcess: "brand",
  Invalid: "danger",
  Declared: "neutral",
  Registry: "neutral",
};

function supplierLink(rule: RuleGap) {
  if (rule.evidenceDocument) return { href: "/proveedor/documentos", label: "Ir al expediente" };
  if (rule.evidence === "Declared")
    return { href: "/proveedor/empresa", label: "Editar en Empresa" };
  return null;
}

/**
 * Rule-by-rule answer to "what is missing to be local": failing rules with concrete actions,
 * passing rules with the room left before failing. Computed by the API with the rules in force today.
 */
export function GapPanel({
  gaps,
  audience,
}: {
  gaps: RegimeGap[];
  audience: "supplier" | "buyer";
}) {
  if (gaps.length === 0) return null;
  const referenceDate = gaps[0].referenceDate;

  return (
    <Panel
      title={
        audience === "supplier" ? "Qué te falta para ser local" : "Qué le falta para ser local"
      }
      actions={
        <span className="text-muted-foreground text-xs">
          Calculado al <span className="font-mono">{formatDate(referenceDate)}</span>
        </span>
      }
      bodyClassName="divide-y"
    >
      {gaps.map((gap) => (
        <RegimeGapBlock key={gap.regime} gap={gap} audience={audience} />
      ))}
    </Panel>
  );
}

function RegimeGapBlock({ gap, audience }: { gap: RegimeGap; audience: "supplier" | "buyer" }) {
  const failing = gap.rules.filter((r) => !r.passed);
  const withMargin = gap.rules.filter((r) => r.passed && r.margin);
  const plainPassing = gap.rules.filter((r) => r.passed && !r.margin);

  return (
    <div className="space-y-3 px-5 py-4">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-sm font-medium">
          {gap.regimeName}{" "}
          <span className="text-muted-foreground font-mono text-xs font-normal">
            reglas v{gap.rulesVersion}
          </span>
        </h3>
        {gap.isLocal ? (
          <Chip tone="success">Cumple</Chip>
        ) : (
          <Chip tone="danger">
            {failing.length}{" "}
            {failing.length === 1 ? "requisito pendiente" : "requisitos pendientes"}
          </Chip>
        )}
      </div>

      {failing.length > 0 && (
        <ul className="space-y-3">
          {failing.map((rule) => {
            const link = audience === "supplier" ? supplierLink(rule) : null;
            return (
              <li key={rule.rule} className="flex gap-3">
                <X className="text-danger mt-0.5 size-4 shrink-0" strokeWidth={2} />
                <div className="min-w-0 flex-1 space-y-1.5">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="text-sm font-medium">{rule.label}</span>
                    <Chip tone={evidenceTone[rule.evidence]}>{evidenceLabel[rule.evidence]}</Chip>
                  </div>
                  <p className="text-muted-foreground text-xs">{rule.message}</p>
                  {rule.actions.length > 0 && (
                    <ul className="space-y-1">
                      {rule.actions.map((action) => (
                        <li key={action} className="flex gap-2 text-sm">
                          <ArrowRight
                            className="text-brand mt-1 size-3.5 shrink-0"
                            strokeWidth={1.75}
                          />
                          <span>{action}</span>
                        </li>
                      ))}
                    </ul>
                  )}
                  {link && (
                    <Link
                      href={link.href}
                      className="text-brand inline-flex items-center gap-1 text-xs font-medium hover:underline"
                    >
                      {link.label}
                      <ArrowRight className="size-3" strokeWidth={1.75} />
                    </Link>
                  )}
                </div>
              </li>
            );
          })}
        </ul>
      )}

      {withMargin.length > 0 && (
        <ul className="space-y-2.5">
          {withMargin.map((rule) => (
            <li key={rule.rule} className="flex gap-3">
              <Check className="text-success mt-0.5 size-4 shrink-0" strokeWidth={2} />
              <div className="min-w-0 space-y-0.5">
                <p className="text-sm">
                  {rule.label}{" "}
                  <span className="text-muted-foreground font-mono text-xs">
                    {rule.observed}
                    {rule.unit} / {rule.required}
                    {rule.unit}
                  </span>
                </p>
                <p
                  className={
                    rule.atLimit ? "text-warning text-xs" : "text-muted-foreground text-xs"
                  }
                >
                  {rule.margin}
                </p>
              </div>
            </li>
          ))}
        </ul>
      )}

      {plainPassing.length > 0 && (
        <p className="text-muted-foreground flex gap-3 text-xs">
          <Check className="text-success size-4 shrink-0" strokeWidth={2} />
          <span>Cumple: {plainPassing.map((r) => r.label).join(" · ")}</span>
        </p>
      )}
    </div>
  );
}
