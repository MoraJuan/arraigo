"use client";

import { BellRing, CalendarClock, CircleX, Clock } from "lucide-react";
import Link from "next/link";
import { PageHeader } from "@/components/page-header";
import { CardsSkeleton, EmptyState, ErrorState } from "@/components/states";
import { Chip } from "@/components/status";
import { useApi } from "@/hooks/use-api";
import { api, unwrap } from "@/lib/api/client";
import type { ExpiryAlert } from "@/lib/api/types";
import { formatDate } from "@/lib/format";
import { documentTypeLabel } from "@/lib/labels";

const SOON_DAYS = 15;

export default function AlertsPage() {
  const { data, error, loading, reload } = useApi("alerts", () =>
    unwrap(api.GET("/api/v1/alertas/vencimientos")),
  );
  const alerts = [...(data ?? [])].sort((a, b) => a.daysLeft - b.daysLeft);
  const groups = [
    {
      key: "expired",
      title: "Vencidos",
      icon: <CircleX className="text-danger size-4" strokeWidth={1.5} />,
      items: alerts.filter((a) => a.expired),
    },
    {
      key: "soon",
      title: `Vencen en ${SOON_DAYS} días o menos`,
      icon: <Clock className="text-warning size-4" strokeWidth={1.5} />,
      items: alerts.filter((a) => !a.expired && a.daysLeft <= SOON_DAYS),
    },
    {
      key: "later",
      title: "Próximos vencimientos",
      icon: <CalendarClock className="text-muted-foreground size-4" strokeWidth={1.5} />,
      items: alerts.filter((a) => !a.expired && a.daysLeft > SOON_DAYS),
    },
  ].filter((g) => g.items.length > 0);

  return (
    <>
      <PageHeader
        eyebrow="Alertas"
        title="Vencimientos"
        description="Documentos vencidos o por vencer: un documento vencido hace que el proveedor deje de ser local."
        actions={
          data && (
            <>
              <Chip tone="danger">
                <span className="font-mono">{alerts.filter((a) => a.expired).length}</span> vencidos
              </Chip>
              <Chip tone="warning">
                <span className="font-mono">
                  {alerts.filter((a) => !a.expired && a.daysLeft <= SOON_DAYS).length}
                </span>{" "}
                por vencer
              </Chip>
            </>
          )
        }
      />
      {loading ? (
        <CardsSkeleton count={2} className="md:grid-cols-1" />
      ) : error ? (
        <ErrorState message={error} onRetry={reload} />
      ) : groups.length === 0 ? (
        <EmptyState
          icon={<BellRing className="size-6" strokeWidth={1.5} />}
          title="No hay vencimientos próximos"
          description="Todos los documentos de tus proveedores están vigentes."
        />
      ) : (
        <div className="space-y-6">
          {groups.map((group) => (
            <section key={group.key} className="bg-card overflow-hidden rounded-xl border">
              <h2 className="flex items-center gap-2 border-b px-5 py-3 text-sm font-medium">
                {group.icon}
                {group.title}
                <span className="text-muted-foreground font-mono text-xs">
                  ({group.items.length})
                </span>
              </h2>
              <ul className="divide-y">
                {group.items.map((alert) => (
                  <AlertRow key={alert.documentId} alert={alert} />
                ))}
              </ul>
            </section>
          ))}
        </div>
      )}
    </>
  );
}

function AlertRow({ alert }: { alert: ExpiryAlert }) {
  const tone = alert.expired ? "danger" : alert.daysLeft <= SOON_DAYS ? "warning" : "neutral";
  const days = Math.abs(alert.daysLeft);
  return (
    <li className="flex flex-col gap-2 px-5 py-3 sm:flex-row sm:items-center sm:gap-4">
      <div className="min-w-0 flex-1">
        <Link
          href={`/minera/proveedores/${alert.supplierId}`}
          className="hover:text-brand block truncate font-medium"
        >
          {alert.supplierName}
        </Link>
        <Link
          href={`/minera/documentos/${alert.documentId}`}
          className="text-muted-foreground hover:text-foreground text-xs"
        >
          {documentTypeLabel[alert.type] ?? alert.typeName}
        </Link>
      </div>
      <div className="flex items-center gap-3">
        <span className="font-mono text-xs">{formatDate(alert.expiresOn)}</span>
        <Chip tone={tone} className="font-mono">
          {alert.expired
            ? `vencido hace ${days} ${days === 1 ? "día" : "días"}`
            : alert.daysLeft === 0
              ? "vence hoy"
              : `${days} ${days === 1 ? "día" : "días"}`}
        </Chip>
      </div>
    </li>
  );
}
