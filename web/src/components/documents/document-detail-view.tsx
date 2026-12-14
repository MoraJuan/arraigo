"use client";

import { ArrowLeft, Radio } from "lucide-react";
import Link from "next/link";
import type { ReactNode } from "react";
import { DocumentFile, type DocumentScope } from "@/components/documents/document-file";
import { ExtractedFields } from "@/components/documents/extracted-fields";
import { FindingsList } from "@/components/findings-list";
import { ErrorState, PageSkeleton } from "@/components/states";
import { DocumentStatusChip, isInFlight } from "@/components/status";
import { useApi, useInterval } from "@/hooks/use-api";
import { api, unwrap } from "@/lib/api/client";
import type { DocumentDetail } from "@/lib/api/types";
import { formatDate, formatDateTime } from "@/lib/format";
import { documentTypeLabel } from "@/lib/labels";

export function useDocumentDetail(id: string, scope: DocumentScope) {
  const query = useApi<DocumentDetail>(`doc:${scope}:${id}`, () =>
    scope === "me"
      ? unwrap(api.GET("/api/v1/me/documentos/{id}", { params: { path: { id } } }))
      : unwrap(api.GET("/api/v1/documentos/{id}", { params: { path: { id } } })),
  );
  return query;
}

/** Header with type, status and dates; shared by the read-only and the review views. */
export function DocumentHeader({
  doc,
  backHref,
  backLabel,
}: {
  doc: DocumentDetail;
  backHref: string;
  backLabel: string;
}) {
  return (
    <div className="mb-5 space-y-3">
      <Link
        href={backHref}
        className="text-muted-foreground hover:text-foreground inline-flex items-center gap-1 text-sm"
      >
        <ArrowLeft className="size-4" strokeWidth={1.5} />
        {backLabel}
      </Link>
      <div className="flex flex-col gap-2 sm:flex-row sm:items-end sm:justify-between">
        <div className="space-y-0.5">
          <p className="text-muted-foreground text-xs font-medium">{doc.supplierName}</p>
          <h1 className="text-xl font-semibold tracking-tight sm:text-2xl">
            {documentTypeLabel[doc.type] ?? doc.typeName}
          </h1>
        </div>
        <DocumentStatusChip status={doc.status} />
      </div>
      <dl className="text-muted-foreground flex flex-wrap gap-x-6 gap-y-1 text-xs">
        <div>
          Subido <span className="text-foreground">{formatDateTime(doc.uploadedAt)}</span>
        </div>
        <div>
          Vence <span className="text-foreground font-mono">{formatDate(doc.expiresOn)}</span>
        </div>
        {doc.extractionConfidence !== null && (
          <div>
            Confianza global{" "}
            <span className="text-foreground font-mono">
              {Math.round(doc.extractionConfidence * 100)}%
            </span>
          </div>
        )}
      </dl>
    </div>
  );
}

/** Split screen: original file left, extracted fields and findings right. */
export function DocumentSplit({
  doc,
  scope,
  children,
}: {
  doc: DocumentDetail;
  scope: DocumentScope;
  children: ReactNode;
}) {
  return (
    <div className="grid gap-5 lg:grid-cols-[minmax(0,1.15fr)_minmax(0,1fr)]">
      <div className="lg:sticky lg:top-20 lg:h-[calc(100dvh-7rem)]">
        <DocumentFile id={doc.id} scope={scope} fileName={doc.originalFileName} />
      </div>
      <div className="min-w-0 space-y-5">{children}</div>
    </div>
  );
}

export function DocumentDetailView({
  id,
  scope,
  backHref,
  backLabel,
}: {
  id: string;
  scope: DocumentScope;
  backHref: string | ((doc: DocumentDetail) => string);
  backLabel: string;
}) {
  const { data: doc, error, loading, reload } = useDocumentDetail(id, scope);
  const inFlight = doc ? isInFlight(doc.status) : false;
  // Poll while the document is being analyzed.
  useInterval(() => void reload(), inFlight ? 2000 : null);

  if (loading) return <PageSkeleton />;
  if (error && !doc) return <ErrorState message={error} onRetry={reload} />;
  if (!doc) return null;

  return (
    <>
      <DocumentHeader
        doc={doc}
        backHref={typeof backHref === "string" ? backHref : backHref(doc)}
        backLabel={backLabel}
      />
      <DocumentSplit doc={doc} scope={scope}>
        <section className="space-y-3">
          <div className="flex items-center justify-between">
            <h2 className="text-sm font-medium">Extracción por IA</h2>
            {inFlight && (
              <span className="text-brand inline-flex items-center gap-1 text-xs">
                <Radio className="size-3.5 animate-pulse" strokeWidth={1.5} />
                Leyendo en tiempo real…
              </span>
            )}
          </div>
          {doc.processingError && <ErrorState message={doc.processingError} />}
          <ExtractedFields fields={doc.fields} analyzing={inFlight} />
        </section>
        <section className="space-y-3">
          <h2 className="text-sm font-medium">Observaciones</h2>
          {inFlight ? (
            <p className="text-muted-foreground text-sm">
              Las validaciones se calculan cuando termina la lectura.
            </p>
          ) : (
            <FindingsList findings={doc.findings} />
          )}
        </section>
      </DocumentSplit>
    </>
  );
}
