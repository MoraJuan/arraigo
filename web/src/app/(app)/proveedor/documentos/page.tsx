"use client";

import { CircleDashed, Upload } from "lucide-react";
import Link from "next/link";
import { useState } from "react";
import { DocumentsTable, ExpiryText } from "@/components/documents/documents-table";
import { PageHeader } from "@/components/page-header";
import { CardsSkeleton, EmptyState, ErrorState, TableSkeleton } from "@/components/states";
import { Chip, DocumentStatusChip, isInFlight } from "@/components/status";
import { Button } from "@/components/ui/button";
import { useApi, useInterval } from "@/hooks/use-api";
import { api, unwrap } from "@/lib/api/client";
import type { DocumentSummary, DocumentType } from "@/lib/api/types";
import { daysUntil } from "@/lib/format";
import { DOCUMENT_TYPES, documentTypeHint, documentTypeLabel } from "@/lib/labels";
import { UploadZone } from "./upload-zone";

function latestOfType(documents: DocumentSummary[], type: DocumentType) {
  return documents
    .filter((d) => d.type === type && d.status !== "Rejected")
    .sort((a, b) => b.uploadedAt.localeCompare(a.uploadedAt))[0];
}

export default function MyDocumentsPage() {
  const { data, error, loading, reload } = useApi("me:documents", () =>
    unwrap(api.GET("/api/v1/me/documentos")),
  );
  const documents = data ?? [];
  const analyzing = documents.some((d) => isInFlight(d.status));
  useInterval(() => void reload(), analyzing ? 2000 : null);

  const missing = DOCUMENT_TYPES.filter((t) => !latestOfType(documents, t));
  const [chosenType, setChosenType] = useState<DocumentType | null>(null);
  const uploadType = chosenType ?? missing[0] ?? "ArcaCertificate";

  function startUpload(type: DocumentType) {
    setChosenType(type);
    document.getElementById("carga")?.scrollIntoView({ behavior: "smooth", block: "center" });
  }

  return (
    <>
      <PageHeader
        eyebrow="Expediente"
        title="Mis documentos"
        description="La IA lee cada documento, valida que sea coherente con el resto y actualiza tu estado en los dos regímenes."
        actions={
          data &&
          (missing.length === 0 ? (
            <Chip tone="success">Expediente completo</Chip>
          ) : (
            <Chip tone="warning">
              Faltan <span className="font-mono">{missing.length}</span> de 6
            </Chip>
          ))
        }
      />

      {error && !data && <ErrorState message={error} onRetry={reload} className="mb-6" />}

      <section className="mb-8">
        <h2 className="section-title mb-3">Documentación requerida</h2>
        {loading ? (
          <CardsSkeleton count={6} />
        ) : (
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {DOCUMENT_TYPES.map((type) => {
              const doc = latestOfType(documents, type);
              return (
                <div
                  key={type}
                  className={`bg-card flex flex-col justify-between gap-3 rounded-xl border p-4 ${doc ? "" : "border-dashed"}`}
                >
                  <div className="space-y-1">
                    <div className="flex items-start justify-between gap-2">
                      <h3 className="text-sm font-medium">{documentTypeLabel[type]}</h3>
                      {doc ? (
                        <DocumentStatusChip status={doc.status} />
                      ) : (
                        <Chip tone="neutral">
                          <CircleDashed className="size-3" strokeWidth={2} />
                          Falta
                        </Chip>
                      )}
                    </div>
                    <p className="text-muted-foreground text-xs">{documentTypeHint[type]}</p>
                  </div>
                  <div className="flex items-center justify-between gap-2">
                    {doc ? (
                      <>
                        <span className="text-muted-foreground text-xs">
                          Vence <ExpiryText date={doc.expiresOn} />
                        </span>
                        <div className="flex items-center gap-1">
                          {(doc.status === "Observed" ||
                            (doc.expiresOn && daysUntil(doc.expiresOn) <= 15)) && (
                            <Button variant="outline" size="xs" onClick={() => startUpload(type)}>
                              <Upload strokeWidth={1.5} />
                              Renovar
                            </Button>
                          )}
                          <Button variant="ghost" size="xs" asChild>
                            <Link href={`/proveedor/documentos/${doc.id}`}>Ver lectura</Link>
                          </Button>
                        </div>
                      </>
                    ) : (
                      <Button variant="outline" size="xs" onClick={() => startUpload(type)}>
                        <Upload strokeWidth={1.5} />
                        Subir
                      </Button>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </section>

      <section className="mb-8">
        <UploadZone
          type={uploadType}
          onTypeChange={setChosenType}
          onUploaded={() => {
            setChosenType(null);
            void reload();
          }}
        />
      </section>

      <section>
        <h2 className="section-title mb-3">Historial de cargas</h2>
        {loading ? (
          <TableSkeleton rows={3} />
        ) : documents.length === 0 ? (
          <EmptyState
            title="Todavía no subiste documentos"
            description="Empezá por la constancia de inscripción de ARCA: con ella completamos tus datos fiscales."
          />
        ) : (
          <DocumentsTable
            documents={[...documents].sort((a, b) => b.uploadedAt.localeCompare(a.uploadedAt))}
            hrefFor={(id) => `/proveedor/documentos/${id}`}
          />
        )}
      </section>
    </>
  );
}
