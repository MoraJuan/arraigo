"use client";

import {
  ChevronLeft,
  ChevronRight,
  CircleCheck,
  LoaderCircle,
  Search,
  Upload,
  Users,
} from "lucide-react";
import Link from "next/link";
import { usePathname, useRouter, useSearchParams } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { ExpiryText, FindingCounts } from "@/components/documents/documents-table";
import { PageHeader } from "@/components/page-header";
import { EmptyState, ErrorState, TableSkeleton } from "@/components/states";
import { Chip, LocalMark } from "@/components/status";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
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
import type { Regime, ReprominImportResult, SupplierCategory } from "@/lib/api/types";
import { formatCuit } from "@/lib/format";
import { categoryLabel } from "@/lib/labels";

const PAGE_SIZE = 20;
const ALL = "all";

export function SuppliersListView({ base }: { base: string }) {
  const router = useRouter();
  const pathname = usePathname();
  const params = useSearchParams();
  const isAdmin = base.startsWith("/admin");
  const fileInput = useRef<HTMLInputElement>(null);
  const [importing, setImporting] = useState(false);
  const [importError, setImportError] = useState<string | null>(null);
  const [importResult, setImportResult] = useState<ReprominImportResult | null>(null);

  const q = params.get("q") ?? "";
  const regimen = (params.get("regimen") as Regime | null) ?? null;
  const esLocal = params.get("esLocal");
  const categoria = (params.get("categoria") as SupplierCategory | null) ?? null;
  const departamento = params.get("departamento") ?? "";
  const page = Math.max(1, Number(params.get("page") ?? 1) || 1);

  function setParams(patch: Record<string, string | null>) {
    const next = new URLSearchParams(params);
    for (const [key, value] of Object.entries(patch)) {
      if (value === null || value === "" || value === ALL) next.delete(key);
      else next.set(key, value);
    }
    if (!("page" in patch)) next.delete("page");
    const qs = next.toString();
    router.replace(qs ? `${pathname}?${qs}` : pathname, { scroll: false });
  }

  const key = `suppliers:${params.toString()}`;
  const { data, error, loading, reload } = useApi(
    key,
    () =>
      unwrap(
        api.GET("/api/v1/proveedores", {
          params: {
            query: {
              q: q || undefined,
              regimen: regimen ?? undefined,
              esLocal: esLocal === null ? undefined : esLocal === "true",
              categoria: categoria ?? undefined,
              departamento: departamento || undefined,
              page,
              pageSize: PAGE_SIZE,
            },
          },
        }),
      ),
    { keepPrevious: true },
  );

  async function importRepromin(file: File) {
    setImporting(true);
    setImportError(null);
    setImportResult(null);
    const form = new FormData();
    form.append("archivo", file);
    try {
      const result = await unwrap(
        api.POST("/api/v1/repromin/import", {
          body: {},
          bodySerializer: () => form,
        }),
      );
      setImportResult(result);
      await reload();
    } catch (err) {
      setImportError(errorMessage(err));
    } finally {
      setImporting(false);
      if (fileInput.current) fileInput.current.value = "";
    }
  }

  const totalPages = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;

  return (
    <>
      <PageHeader
        title="Proveedores"
        description={
          data ? (
            <>
              <span className="font-mono">{data.total}</span> proveedores
              {q && (
                <>
                  {" "}
                  para «<span className="text-foreground">{q}</span>»
                </>
              )}
            </>
          ) : (
            "Estado de localidad, validaciones y vencimientos."
          )
        }
        actions={
          isAdmin && (
            <>
              <input
                ref={fileInput}
                type="file"
                accept=".csv,text/csv"
                className="sr-only"
                onChange={(e) => {
                  const file = e.target.files?.[0];
                  if (file) void importRepromin(file);
                }}
              />
              <Button
                variant="outline"
                size="sm"
                disabled={importing}
                onClick={() => fileInput.current?.click()}
                title="CSV con columnas: cuit,estado,vencimiento"
              >
                {importing ? (
                  <LoaderCircle className="animate-spin" strokeWidth={1.5} />
                ) : (
                  <Upload strokeWidth={1.5} />
                )}
                Importar RE.PRO.MIN.
              </Button>
            </>
          )
        }
      />

      {importError && <ErrorState message={importError} className="mb-4" />}

      {importResult && (
        <div className="bg-card mb-4 space-y-2 rounded-xl border p-4 text-sm">
          <div className="flex flex-wrap items-center gap-2">
            <CircleCheck className="text-success size-4" strokeWidth={1.5} />
            <span>
              Padrón actualizado: <strong className="font-mono">{importResult.updated}</strong>{" "}
              registros, <strong className="font-mono">{importResult.reassessed}</strong>{" "}
              proveedores re-evaluados.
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

      <div className="bg-card mb-4 grid gap-3 rounded-xl border p-3 sm:grid-cols-2 lg:grid-cols-[minmax(0,1.6fr)_repeat(4,minmax(0,1fr))]">
        <SearchInput initial={q} onSearch={(value) => setParams({ q: value })} />
        <Select
          value={regimen ?? ALL}
          onValueChange={(value) =>
            setParams({ regimen: value, esLocal: value === ALL ? null : esLocal })
          }
        >
          <SelectTrigger aria-label="Régimen" className="w-full">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todos los regímenes</SelectItem>
            <SelectItem value="SanJuan2827M">Local San Juan</SelectItem>
            <SelectItem value="Rigi">RIGI</SelectItem>
          </SelectContent>
        </Select>
        <Select
          value={esLocal ?? ALL}
          disabled={!regimen}
          onValueChange={(value) => setParams({ esLocal: value })}
        >
          <SelectTrigger aria-label="Condición" className="w-full">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>{regimen ? "Local y no local" : "Elegí un régimen"}</SelectItem>
            <SelectItem value="true">Solo locales</SelectItem>
            <SelectItem value="false">Solo no locales</SelectItem>
          </SelectContent>
        </Select>
        <Select value={categoria ?? ALL} onValueChange={(value) => setParams({ categoria: value })}>
          <SelectTrigger aria-label="Categoría" className="w-full">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            <SelectItem value={ALL}>Todas las categorías</SelectItem>
            {Object.entries(categoryLabel).map(([value, label]) => (
              <SelectItem key={value} value={value}>
                {label}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
        <DepartmentInput
          initial={departamento}
          onChange={(value) => setParams({ departamento: value })}
        />
      </div>

      {error && <ErrorState message={error} onRetry={reload} className="mb-4" />}

      {loading ? (
        <TableSkeleton rows={8} />
      ) : data && data.items.length === 0 ? (
        <EmptyState
          icon={<Users className="size-6" strokeWidth={1.5} />}
          title="No encontramos proveedores"
          description="Probá con otro nombre, CUIT o quitá algunos filtros."
        />
      ) : data ? (
        <div className="bg-card overflow-hidden rounded-xl border">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Proveedor</TableHead>
                <TableHead className="hidden lg:table-cell">Categoría</TableHead>
                <TableHead className="hidden md:table-cell">Domicilio operativo</TableHead>
                <TableHead>Localidad</TableHead>
                <TableHead className="hidden sm:table-cell">Validaciones</TableHead>
                <TableHead className="hidden md:table-cell">Próximo vencimiento</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {data.items.map((s) => (
                <TableRow key={s.id}>
                  <TableCell className="max-w-[18rem]">
                    <Link
                      href={`${base}/${s.id}`}
                      className="hover:text-brand block truncate font-medium"
                    >
                      {s.legalName}
                    </Link>
                    <span className="text-muted-foreground font-mono text-xs">
                      {formatCuit(s.cuit)}
                    </span>
                  </TableCell>
                  <TableCell className="hidden text-sm lg:table-cell">
                    {s.category ? categoryLabel[s.category] : "—"}
                  </TableCell>
                  <TableCell className="hidden text-sm md:table-cell">
                    {s.operationalDepartment ?? "—"}
                    {s.operationalProvince && (
                      <span className="text-muted-foreground block text-xs">
                        {s.operationalProvince}
                      </span>
                    )}
                  </TableCell>
                  <TableCell>
                    <div className="flex flex-wrap gap-1">
                      <LocalMark value={s.isLocalSanJuan} label="SJ" />
                      <LocalMark value={s.isLocalRigi} label="RIGI" />
                    </div>
                  </TableCell>
                  <TableCell className="hidden sm:table-cell">
                    <FindingCounts errors={s.errorCount} warnings={s.warningCount} />
                  </TableCell>
                  <TableCell className="hidden md:table-cell">
                    <ExpiryText date={s.nextExpiry} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
          <div className="text-muted-foreground flex items-center justify-between border-t px-4 py-2.5 text-xs">
            <span>
              Página <span className="font-mono">{data.page}</span> de{" "}
              <span className="font-mono">{totalPages}</span>
            </span>
            <div className="flex gap-1">
              <Button
                variant="outline"
                size="icon-sm"
                aria-label="Página anterior"
                disabled={page <= 1}
                onClick={() => setParams({ page: String(page - 1) })}
              >
                <ChevronLeft strokeWidth={1.5} />
              </Button>
              <Button
                variant="outline"
                size="icon-sm"
                aria-label="Página siguiente"
                disabled={page >= totalPages}
                onClick={() => setParams({ page: String(page + 1) })}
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

/** Text input that reports its value after the user stops typing. */
function useDebounced(value: string, onChange: (value: string) => void, initial: string) {
  useEffect(() => {
    if (value === initial) return;
    const id = window.setTimeout(() => onChange(value), 350);
    return () => window.clearTimeout(id);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- only react to typing
  }, [value]);
}

function SearchInput({ initial, onSearch }: { initial: string; onSearch: (v: string) => void }) {
  const [value, setValue] = useSyncedState(initial);
  useDebounced(value, onSearch, initial);
  return (
    <div className="relative sm:col-span-2 lg:col-span-1">
      <Search
        className="text-muted-foreground pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2"
        strokeWidth={1.5}
      />
      <Input
        type="search"
        aria-label="Buscar por razón social o CUIT"
        placeholder="Razón social o CUIT…"
        className="pl-9"
        value={value}
        onChange={(e) => setValue(e.target.value)}
      />
    </div>
  );
}

function DepartmentInput({
  initial,
  onChange,
}: {
  initial: string;
  onChange: (v: string) => void;
}) {
  const [value, setValue] = useSyncedState(initial);
  useDebounced(value, onChange, initial);
  return (
    <Input
      aria-label="Departamento"
      placeholder="Departamento"
      value={value}
      onChange={(e) => setValue(e.target.value)}
    />
  );
}

/** Local input state that resets when the URL value changes from outside (e.g. Ctrl+K search). */
function useSyncedState(external: string) {
  const [value, setValue] = useState(external);
  const [seen, setSeen] = useState(external);
  if (seen !== external) {
    setSeen(external);
    setValue(external);
  }
  return [value, setValue] as const;
}
