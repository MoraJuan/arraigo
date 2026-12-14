"use client";

import { ChevronRight, ClipboardCheck } from "lucide-react";
import Link from "next/link";
import { PageHeader } from "@/components/page-header";
import { EmptyState, ErrorState, TableSkeleton } from "@/components/states";
import { Chip } from "@/components/status";
import { LOW_CONFIDENCE } from "@/components/documents/extracted-fields";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { useApi } from "@/hooks/use-api";
import { api, unwrap } from "@/lib/api/client";
import { formatDateTime } from "@/lib/format";
import { documentTypeLabel } from "@/lib/labels";

export default function ReviewQueuePage() {
  const { data, error, loading, reload } = useApi("review-queue", () =>
    unwrap(api.GET("/api/v1/revision/documentos")),
  );
  const queue = [...(data ?? [])].sort((a, b) => a.uploadedAt.localeCompare(b.uploadedAt));

  return (
    <>
      <PageHeader
        eyebrow="Administración"
        title="Cola de revisión"
        description="Documentos que la IA no pudo leer con confianza suficiente. Corregí los campos y aprobalos o rechazalos."
        actions={
          data && (
            <Chip tone={queue.length > 0 ? "warning" : "success"}>
              <span className="font-mono">{queue.length}</span> pendientes
            </Chip>
          )
        }
      />
      {loading ? (
        <TableSkeleton />
      ) : error ? (
        <ErrorState message={error} onRetry={reload} />
      ) : queue.length === 0 ? (
        <EmptyState
          icon={<ClipboardCheck className="size-6" strokeWidth={1.5} />}
          title="No hay documentos para revisar"
          description="Cuando la IA marque un documento con baja confianza, va a aparecer acá."
        />
      ) : (
        <div className="bg-card overflow-hidden rounded-xl border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Proveedor</TableHead>
                <TableHead>Documento</TableHead>
                <TableHead className="hidden md:table-cell">Subido</TableHead>
                <TableHead>Confianza</TableHead>
                <TableHead className="w-8" />
              </TableRow>
            </TableHeader>
            <TableBody>
              {queue.map((item) => (
                <TableRow key={item.id} className="group">
                  <TableCell className="max-w-[14rem]">
                    <Link
                      href={`/admin/revision/${item.id}`}
                      className="hover:text-brand block truncate font-medium"
                    >
                      {item.supplierName}
                    </Link>
                  </TableCell>
                  <TableCell className="max-w-[16rem]">
                    <span className="block truncate">
                      {documentTypeLabel[item.type] ?? item.typeName}
                    </span>
                    <span className="text-muted-foreground block truncate text-xs">
                      {item.processingError ?? item.originalFileName}
                    </span>
                  </TableCell>
                  <TableCell className="text-muted-foreground hidden text-xs md:table-cell">
                    {formatDateTime(item.uploadedAt)}
                  </TableCell>
                  <TableCell>
                    {item.extractionConfidence === null ? (
                      <Chip tone="danger">Sin lectura</Chip>
                    ) : (
                      <Chip
                        tone={item.extractionConfidence < LOW_CONFIDENCE ? "warning" : "neutral"}
                        className="font-mono"
                      >
                        {Math.round(item.extractionConfidence * 100)}%
                      </Chip>
                    )}
                  </TableCell>
                  <TableCell>
                    <Link href={`/admin/revision/${item.id}`} aria-label="Revisar documento">
                      <ChevronRight
                        className="text-muted-foreground group-hover:text-foreground size-4"
                        strokeWidth={1.5}
                      />
                    </Link>
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </div>
      )}
    </>
  );
}
