"use client";

import { ChevronLeft, ChevronRight, History } from "lucide-react";
import { useState } from "react";
import { PageHeader } from "@/components/page-header";
import { EmptyState, ErrorState, TableSkeleton } from "@/components/states";
import { Chip } from "@/components/status";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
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

const ALL = "all";
const PAGE_SIZE = 25;

const ENTITIES: { value: string; label: string }[] = [
  { value: "Document", label: "Documentos" },
  { value: "Supplier", label: "Proveedores" },
  { value: "Repromin", label: "RE.PRO.MIN." },
  { value: "ExchangeRate", label: "Tipos de cambio" },
  { value: "MiningCompany", label: "Mineras" },
  { value: "MiningProject", label: "Proyectos" },
];

export default function AuditPage() {
  const [entity, setEntity] = useState(ALL);
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [page, setPage] = useState(1);

  const query = useApi(
    `audit:${entity}:${from}:${to}:${page}`,
    () =>
      unwrap(
        api.GET("/api/v1/auditoria", {
          params: {
            query: {
              entidad: entity === ALL ? undefined : entity,
              desde: from || undefined,
              hasta: to || undefined,
              page,
              pageSize: PAGE_SIZE,
            },
          },
        }),
      ),
    { keepPrevious: true },
  );

  const totalPages = query.data
    ? Math.max(1, Math.ceil(query.data.total / query.data.pageSize))
    : 1;

  return (
    <>
      <PageHeader
        title="Auditoría"
        description="Historial de correcciones, re-evaluaciones, padrón RE.PRO.MIN. y cambios administrativos."
      />

      <div className="bg-card mb-5 grid gap-3 rounded-xl border p-4 sm:grid-cols-3">
        <div className="space-y-1.5">
          <Label htmlFor="audit-entity" className="text-muted-foreground text-xs">
            Entidad
          </Label>
          <Select
            value={entity}
            onValueChange={(v) => {
              setEntity(v);
              setPage(1);
            }}
          >
            <SelectTrigger id="audit-entity" className="w-full">
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              <SelectItem value={ALL}>Todas las entidades</SelectItem>
              {ENTITIES.map((e) => (
                <SelectItem key={e.value} value={e.value}>
                  {e.label}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="audit-from" className="text-muted-foreground text-xs">
            Desde
          </Label>
          <Input
            id="audit-from"
            type="date"
            value={from}
            onChange={(e) => {
              setFrom(e.target.value);
              setPage(1);
            }}
          />
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="audit-to" className="text-muted-foreground text-xs">
            Hasta
          </Label>
          <Input
            id="audit-to"
            type="date"
            value={to}
            onChange={(e) => {
              setTo(e.target.value);
              setPage(1);
            }}
          />
        </div>
      </div>

      {query.error && <ErrorState message={query.error} onRetry={query.reload} className="mb-4" />}

      {query.loading ? (
        <TableSkeleton rows={8} />
      ) : query.data && query.data.items.length === 0 ? (
        <EmptyState
          icon={<History className="size-6" strokeWidth={1.5} />}
          title="Sin eventos registrados"
          description="Los cambios administrativos y revisiones aparecen acá automáticamente."
        />
      ) : query.data ? (
        <div className="bg-card overflow-hidden rounded-xl border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Fecha</TableHead>
                <TableHead>Acción</TableHead>
                <TableHead className="hidden md:table-cell">Usuario</TableHead>
                <TableHead>Detalle</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {query.data.items.map((row) => (
                <TableRow key={row.id}>
                  <TableCell className="text-muted-foreground font-mono text-xs whitespace-nowrap">
                    {formatDateTime(row.at)}
                  </TableCell>
                  <TableCell>
                    <div className="flex flex-wrap items-center gap-1.5">
                      <Chip tone="neutral" className="font-mono text-[11px]">
                        {row.action}
                      </Chip>
                      <span className="text-muted-foreground text-xs">{row.entity}</span>
                    </div>
                  </TableCell>
                  <TableCell className="hidden text-xs md:table-cell">
                    {row.userName ?? row.userEmail ?? "Sistema"}
                  </TableCell>
                  <TableCell className="max-w-md text-xs">
                    <span className="block truncate">{row.after || "—"}</span>
                    {row.before && (
                      <span className="text-muted-foreground block truncate font-mono text-[11px]">
                        antes: {row.before}
                      </span>
                    )}
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
          <div className="text-muted-foreground flex items-center justify-between border-t px-4 py-2.5 text-xs">
            <span>
              Página <span className="font-mono">{query.data.page}</span> de{" "}
              <span className="font-mono">{totalPages}</span> ·{" "}
              <span className="font-mono">{query.data.total}</span> eventos
            </span>
            <div className="flex gap-1">
              <Button
                variant="outline"
                size="icon-sm"
                aria-label="Página anterior"
                disabled={page <= 1}
                onClick={() => setPage((p) => p - 1)}
              >
                <ChevronLeft strokeWidth={1.5} />
              </Button>
              <Button
                variant="outline"
                size="icon-sm"
                aria-label="Página siguiente"
                disabled={page >= totalPages}
                onClick={() => setPage((p) => p + 1)}
              >
                <ChevronRight strokeWidth={1.5} />
              </Button>
            </div>
          </div>
        </div>
      ) : null}
    </>
  );
}
