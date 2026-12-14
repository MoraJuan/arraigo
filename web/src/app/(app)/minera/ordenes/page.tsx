"use client";

import {
  ChevronLeft,
  ChevronRight,
  CircleCheck,
  LoaderCircle,
  ReceiptText,
  Upload,
} from "lucide-react";
import Link from "next/link";
import { useRef, useState } from "react";
import { PageHeader } from "@/components/page-header";
import { EmptyState, ErrorState, TableSkeleton } from "@/components/states";
import { Chip } from "@/components/status";
import { Button } from "@/components/ui/button";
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
import { api, errorMessage, unwrap } from "@/lib/api/client";
import type { ImportResult } from "@/lib/api/types";
import { formatDate, formatMoney, formatNumber } from "@/lib/format";
import { orderTypeLabel } from "@/lib/labels";

const PAGE_SIZE = 25;

export default function OrdersPage() {
  const projects = useApi("projects", () => unwrap(api.GET("/api/v1/proyectos")));
  const [selected, setSelected] = useState<string | null>(null);
  const [page, setPage] = useState(1);
  const [importing, setImporting] = useState(false);
  const [importError, setImportError] = useState<string | null>(null);
  const [importResult, setImportResult] = useState<ImportResult | null>(null);
  const fileInput = useRef<HTMLInputElement>(null);

  const projectId = selected ?? projects.data?.[0]?.id ?? null;
  const orders = useApi(
    projectId ? `orders:${projectId}:${page}` : null,
    () =>
      unwrap(
        api.GET("/api/v1/proyectos/{id}/ordenes", {
          params: { path: { id: projectId! }, query: { page, pageSize: PAGE_SIZE } },
        }),
      ),
    { keepPrevious: true },
  );

  async function importCsv(file: File) {
    if (!projectId) return;
    setImporting(true);
    setImportError(null);
    setImportResult(null);
    const form = new FormData();
    form.append("archivo", file);
    try {
      const result = await unwrap(
        api.POST("/api/v1/proyectos/{id}/ordenes/import", {
          params: { path: { id: projectId } },
          body: {},
          bodySerializer: () => form,
        }),
      );
      setImportResult(result);
      setPage(1);
      await orders.reload();
    } catch (err) {
      setImportError(errorMessage(err));
    } finally {
      setImporting(false);
      if (fileInput.current) fileInput.current.value = "";
    }
  }

  const totalPages = orders.data
    ? Math.max(1, Math.ceil(orders.data.total / orders.data.pageSize))
    : 1;

  return (
    <>
      <PageHeader
        title="Órdenes de compra"
        description={
          orders.data ? (
            <>
              <span className="font-mono">{orders.data.total}</span> órdenes en el proyecto. Las
              órdenes en USD se convierten al tipo de cambio vigente en su fecha.
            </>
          ) : (
            "Historial de órdenes e importación masiva desde CSV."
          )
        }
        actions={
          projectId && (
            <>
              <input
                ref={fileInput}
                type="file"
                accept=".csv,text/csv"
                className="sr-only"
                onChange={(e) => {
                  const file = e.target.files?.[0];
                  if (file) void importCsv(file);
                }}
              />
              <Button size="sm" disabled={importing} onClick={() => fileInput.current?.click()}>
                {importing ? (
                  <LoaderCircle className="animate-spin" strokeWidth={1.5} />
                ) : (
                  <Upload strokeWidth={1.5} />
                )}
                Importar CSV
              </Button>
            </>
          )
        }
      />

      <div className="bg-card mb-4 flex flex-col gap-3 rounded-xl border p-4 sm:flex-row sm:items-end sm:justify-between">
        <div className="space-y-1.5 sm:w-72">
          <Label htmlFor="project" className="text-muted-foreground text-xs">
            Proyecto
          </Label>
          <Select
            value={projectId ?? ""}
            onValueChange={(value) => {
              setSelected(value);
              setPage(1);
              setImportResult(null);
              setImportError(null);
            }}
          >
            <SelectTrigger id="project" className="w-full">
              <SelectValue placeholder={projects.loading ? "Cargando…" : "Elegí un proyecto"} />
            </SelectTrigger>
            <SelectContent>
              {projects.data?.map((p) => (
                <SelectItem key={p.id} value={p.id}>
                  {p.name} {p.rigiAdhered ? "· RIGI" : ""}
                </SelectItem>
              ))}
            </SelectContent>
          </Select>
        </div>
        <p className="text-muted-foreground text-xs">
          CSV:{" "}
          <code className="bg-muted rounded px-1.5 py-0.5 font-mono text-[11px]">
            fecha,cuit_proveedor,monto,moneda,tipo,descripcion
          </code>
        </p>
      </div>

      {importError && <ErrorState message={importError} className="mb-4" />}

      {importResult && (
        <div className="bg-card mb-4 space-y-2 rounded-xl border p-4 text-sm">
          <div className="flex flex-wrap items-center gap-2">
            <CircleCheck className="text-success size-4" strokeWidth={1.5} />
            <span>
              Se importaron <strong className="font-mono">{importResult.imported}</strong> órdenes.
            </span>
            {importResult.errors.length > 0 && (
              <Chip tone="warning">
                <span className="font-mono">{importResult.errors.length}</span> filas con error
              </Chip>
            )}
          </div>
          {importResult.errors.length > 0 && (
            <ul className="text-danger space-y-1 pl-6 text-xs">
              {importResult.errors.map((err, i) => (
                <li key={i}>{err}</li>
              ))}
            </ul>
          )}
        </div>
      )}

      {projects.error && <ErrorState message={projects.error} onRetry={projects.reload} />}
      {orders.error && !orders.data && (
        <ErrorState message={orders.error} onRetry={orders.reload} />
      )}

      {projects.loading || orders.loading ? (
        <TableSkeleton rows={8} />
      ) : orders.data && orders.data.items.length === 0 ? (
        <EmptyState
          icon={<ReceiptText className="size-6" strokeWidth={1.5} />}
          title="No hay órdenes cargadas"
          description="Importá un CSV con órdenes de compra para ver su impacto en el tablero."
        />
      ) : orders.data ? (
        <div className="bg-card overflow-hidden rounded-xl border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Fecha</TableHead>
                <TableHead>Proveedor</TableHead>
                <TableHead>Tipo</TableHead>
                <TableHead className="hidden md:table-cell">Descripción</TableHead>
                <TableHead className="text-right">Monto</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {orders.data.items.map((o) => {
                const isForeign = o.currency.toUpperCase() !== o.baseCurrency.toUpperCase();
                return (
                  <TableRow key={o.id}>
                    <TableCell className="font-mono text-xs">{formatDate(o.date)}</TableCell>
                    <TableCell className="max-w-[16rem]">
                      <Link
                        href={`/minera/proveedores/${o.supplierId}`}
                        className="hover:text-brand block truncate font-medium"
                      >
                        {o.supplierName}
                      </Link>
                    </TableCell>
                    <TableCell>
                      <Chip tone="neutral">{orderTypeLabel[o.type]}</Chip>
                    </TableCell>
                    <TableCell className="text-muted-foreground hidden max-w-[18rem] truncate text-sm md:table-cell">
                      {o.description || "—"}
                    </TableCell>
                    <TableCell className="text-right font-mono text-sm">
                      <span className="block">{formatMoney(o.amount, o.currency)}</span>
                      {isForeign && (
                        <span className="text-muted-foreground block text-[11px]">
                          {o.exchangeRate
                            ? `${formatMoney(o.convertedAmount, o.baseCurrency)} · TC ${formatNumber(o.exchangeRate)}`
                            : "Sin tipo de cambio"}
                        </span>
                      )}
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
          <div className="text-muted-foreground flex items-center justify-between border-t px-4 py-2.5 text-xs">
            <span>
              Página <span className="font-mono">{orders.data.page}</span> de{" "}
              <span className="font-mono">{totalPages}</span>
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
