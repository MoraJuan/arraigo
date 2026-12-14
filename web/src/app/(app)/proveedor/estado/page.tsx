"use client";

import { ArrowRight, Clock, Scale } from "lucide-react";
import Link from "next/link";
import { PageHeader } from "@/components/page-header";
import { CardsSkeleton, EmptyState, ErrorState } from "@/components/states";
import { GapPanel } from "@/components/suppliers/gap-panel";
import { Button } from "@/components/ui/button";
import { RegimesView, latestByRegime } from "@/components/verdict-card";
import { useApi } from "@/hooks/use-api";
import { api, unwrap } from "@/lib/api/client";
import type { DocumentSummary, DocumentType, RuleOutcome } from "@/lib/api/types";
import { daysUntil } from "@/lib/format";

function currentDocuments(documents: DocumentSummary[]): DocumentSummary[] {
  const latest = new Map<DocumentType, DocumentSummary>();
  for (const doc of documents) {
    if (doc.status === "Rejected") continue;
    const prev = latest.get(doc.type);
    if (!prev || doc.uploadedAt.localeCompare(prev.uploadedAt) > 0) latest.set(doc.type, doc);
  }
  return [...latest.values()];
}

function fixLinkFor(outcome: RuleOutcome) {
  const rule = outcome.rule.toLowerCase();
  if (rule.includes("capital")) {
    return { href: "/proveedor/empresa", label: "Editar en Empresa" };
  }
  if (rule.includes("repromin")) {
    return null;
  }
  return { href: "/proveedor/documentos", label: "Ver expediente" };
}

export default function MyStatusPage() {
  const evaluations = useApi("me:evaluations", () => unwrap(api.GET("/api/v1/me/evaluaciones")));
  const documents = useApi("me:documents", () => unwrap(api.GET("/api/v1/me/documentos")));
  const gap = useApi("me:gap", () => unwrap(api.GET("/api/v1/me/brecha")));

  const expiringDocs = currentDocuments(documents.data ?? []).filter(
    (d) => d.expiresOn && daysUntil(d.expiresOn) >= 0 && daysUntil(d.expiresOn) <= 15,
  );
  const expiringSoon = expiringDocs.length > 0;
  const latest = latestByRegime(evaluations.data ?? []);

  return (
    <div className="space-y-6">
      <PageHeader
        title="Regímenes"
        description="Evaluación de tu empresa frente a la Ley 2827-M (San Juan) y el RIGI."
      />

      {expiringSoon && latest.length > 0 && (
        <div className="border-warning/35 bg-warning/8 flex flex-wrap items-center justify-between gap-3 rounded-xl border px-4 py-3 text-sm">
          <div className="flex items-center gap-2.5">
            <Clock className="text-warning size-4 shrink-0" strokeWidth={1.75} />
            <span>
              Tenés <strong className="font-mono">{expiringDocs.length}</strong>{" "}
              {expiringDocs.length === 1 ? "documento que vence" : "documentos que vencen"} en 15
              días o menos.
            </span>
          </div>
          <Link
            href="/proveedor/documentos"
            className="text-brand inline-flex items-center gap-1 text-xs font-medium hover:underline"
          >
            Renovar documentación
            <ArrowRight className="size-3.5" strokeWidth={1.75} />
          </Link>
        </div>
      )}

      {evaluations.loading ? (
        <CardsSkeleton count={2} className="md:grid-cols-2" />
      ) : evaluations.error ? (
        <ErrorState message={evaluations.error} onRetry={evaluations.reload} />
      ) : latest.length === 0 && !gap.data ? (
        <EmptyState
          icon={<Scale className="size-6" strokeWidth={1.5} />}
          title="Todavía no hay evaluaciones"
          description="El veredicto se calcula automáticamente cuando termina la lectura de tus documentos."
          action={
            <Button size="sm" asChild className="mt-2">
              <Link href="/proveedor/documentos">Ir al expediente</Link>
            </Button>
          }
        />
      ) : (
        <div className="space-y-6">
          {gap.data && <GapPanel gaps={gap.data} audience="supplier" />}
          {latest.length > 0 && (
            <RegimesView
              evaluations={latest}
              expiringSoon={expiringSoon}
              actionForOutcome={(outcome) => {
                const link = fixLinkFor(outcome);
                if (!link) return null;
                return (
                  <Link
                    href={link.href}
                    className="text-brand inline-flex shrink-0 items-center gap-1 text-xs font-medium hover:underline"
                  >
                    {link.label}
                    <ArrowRight className="size-3" strokeWidth={1.75} />
                  </Link>
                );
              }}
            />
          )}
        </div>
      )}
    </div>
  );
}
