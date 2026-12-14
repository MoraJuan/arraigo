"use client";

import { Scale } from "lucide-react";
import Link from "next/link";
import { PageHeader } from "@/components/page-header";
import { CardsSkeleton, EmptyState, ErrorState } from "@/components/states";
import { Button } from "@/components/ui/button";
import { VerdictCard, latestByRegime } from "@/components/verdict-card";
import { useApi } from "@/hooks/use-api";
import { api, unwrap } from "@/lib/api/client";
import type { DocumentSummary, DocumentType } from "@/lib/api/types";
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

export default function MyStatusPage() {
  const evaluations = useApi("me:evaluations", () => unwrap(api.GET("/api/v1/me/evaluaciones")));
  const documents = useApi("me:documents", () => unwrap(api.GET("/api/v1/me/documentos")));

  const expiringSoon = currentDocuments(documents.data ?? []).some(
    (d) => d.expiresOn && daysUntil(d.expiresOn) >= 0 && daysUntil(d.expiresOn) <= 15,
  );
  const latest = latestByRegime(evaluations.data ?? []);

  return (
    <>
      <PageHeader
        eyebrow="Regímenes"
        title="Mi estado"
        description="Si sos proveedor local para cada régimen, con el motivo de cada regla: valor observado contra valor requerido."
      />
      {evaluations.loading ? (
        <CardsSkeleton count={2} className="md:grid-cols-2" />
      ) : evaluations.error ? (
        <ErrorState message={evaluations.error} onRetry={evaluations.reload} />
      ) : latest.length === 0 ? (
        <EmptyState
          icon={<Scale className="size-6" strokeWidth={1.5} />}
          title="Todavía no hay evaluaciones"
          description="Te evaluamos automáticamente cuando termina la lectura de tus documentos."
          action={
            <Button size="sm" asChild className="mt-2">
              <Link href="/proveedor/documentos">Subir documentos</Link>
            </Button>
          }
        />
      ) : (
        <div className="grid items-start gap-5 lg:grid-cols-2">
          {latest.map((evaluation) => (
            <VerdictCard key={evaluation.id} evaluation={evaluation} expiringSoon={expiringSoon} />
          ))}
        </div>
      )}
      {expiringSoon && latest.length > 0 && (
        <p className="text-warning mt-4 text-sm">
          Tenés documentos que vencen en 15 días o menos. Renovalos para no perder la condición de
          local.
        </p>
      )}
    </>
  );
}
