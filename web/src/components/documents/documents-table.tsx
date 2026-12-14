import { ChevronRight } from "lucide-react";
import Link from "next/link";
import { DocumentStatusChip } from "@/components/status";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import type { DocumentSummary } from "@/lib/api/types";
import { daysUntil, formatDate, formatDateTime } from "@/lib/format";
import { documentTypeLabel } from "@/lib/labels";

export function ExpiryText({ date }: { date: string | null }) {
  if (!date) return <span className="text-muted-foreground">—</span>;
  const days = daysUntil(date);
  const tone = days < 0 ? "text-danger" : days <= 15 ? "text-warning" : "";
  return (
    <span className={`font-mono text-xs ${tone}`}>
      {formatDate(date)}
      {days < 0 ? " · vencido" : days <= 15 ? ` · ${days} d` : ""}
    </span>
  );
}

export function DocumentsTable({
  documents,
  hrefFor,
}: {
  documents: DocumentSummary[];
  hrefFor: (id: string) => string;
}) {
  return (
    <div className="bg-card overflow-hidden rounded-xl border">
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>Documento</TableHead>
            <TableHead>Estado</TableHead>
            <TableHead className="hidden md:table-cell">Subido</TableHead>
            <TableHead>Vence</TableHead>
            <TableHead className="hidden sm:table-cell">Validaciones</TableHead>
            <TableHead className="w-8" />
          </TableRow>
        </TableHeader>
        <TableBody>
          {documents.map((doc) => (
            <TableRow key={doc.id} className="group">
              <TableCell className="max-w-[16rem]">
                <Link href={hrefFor(doc.id)} className="hover:text-brand block font-medium">
                  {documentTypeLabel[doc.type] ?? doc.typeName}
                </Link>
                <span className="text-muted-foreground block truncate text-xs">
                  {doc.originalFileName}
                </span>
              </TableCell>
              <TableCell>
                <DocumentStatusChip status={doc.status} />
              </TableCell>
              <TableCell className="text-muted-foreground hidden text-xs md:table-cell">
                {formatDateTime(doc.uploadedAt)}
              </TableCell>
              <TableCell>
                <ExpiryText date={doc.expiresOn} />
              </TableCell>
              <TableCell className="hidden sm:table-cell">
                <FindingCounts errors={doc.errorCount} warnings={doc.warningCount} />
              </TableCell>
              <TableCell>
                <Link href={hrefFor(doc.id)} aria-label="Ver documento">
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
  );
}

export function FindingCounts({ errors, warnings }: { errors: number; warnings: number }) {
  if (errors === 0 && warnings === 0)
    return <span className="text-success text-xs">Sin observaciones</span>;
  return (
    <span className="flex gap-3 text-xs">
      {errors > 0 && (
        <span className="text-danger">
          <span className="font-mono">{errors}</span> {errors === 1 ? "error" : "errores"}
        </span>
      )}
      {warnings > 0 && (
        <span className="text-warning">
          <span className="font-mono">{warnings}</span>{" "}
          {warnings === 1 ? "advertencia" : "advertencias"}
        </span>
      )}
    </span>
  );
}
