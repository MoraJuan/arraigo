"use client";

import { FileText } from "lucide-react";
import { useEffect, useState } from "react";
import { ErrorState } from "@/components/states";
import { Skeleton } from "@/components/ui/skeleton";
import { api, errorMessage, unwrap } from "@/lib/api/client";

export type DocumentScope = "me" | "any";

type FileState = { id: string; url?: string; type?: string; error?: string };

/** Downloads the original file with the bearer token and renders it (PDF in iframe, images inline). */
export function DocumentFile({
  id,
  scope,
  fileName,
}: {
  id: string;
  scope: DocumentScope;
  fileName: string;
}) {
  const [state, setState] = useState<FileState>({ id: "" });

  useEffect(() => {
    let url: string | undefined;
    let cancelled = false;
    const request =
      scope === "me"
        ? api.GET("/api/v1/me/documentos/{id}/archivo", {
            params: { path: { id } },
            parseAs: "blob",
          })
        : api.GET("/api/v1/documentos/{id}/archivo", {
            params: { path: { id } },
            parseAs: "blob",
          });
    unwrap(request as Promise<{ data?: Blob; error?: unknown; response: Response }>)
      .then((blob) => {
        if (cancelled) return;
        url = URL.createObjectURL(blob);
        setState({ id, url, type: blob.type });
      })
      .catch((error) => {
        if (!cancelled) setState({ id, error: errorMessage(error) });
      });
    return () => {
      cancelled = true;
      if (url) URL.revokeObjectURL(url);
    };
  }, [id, scope]);

  const current = state.id === id ? state : { id };

  return (
    <div className="bg-card flex h-full min-h-[60vh] flex-col overflow-hidden rounded-xl border">
      <div className="flex items-center gap-2 border-b px-4 py-2.5 text-sm">
        <FileText className="text-muted-foreground size-4 shrink-0" strokeWidth={1.5} />
        <span className="truncate font-medium">{fileName}</span>
        <span className="text-muted-foreground ml-auto text-xs">Documento original</span>
      </div>
      <div className="bg-muted/40 relative flex-1">
        {current.error ? (
          <div className="p-4">
            <ErrorState message={current.error} />
          </div>
        ) : !current.url ? (
          <div className="space-y-3 p-6">
            <Skeleton className="mx-auto h-[50vh] w-full max-w-md" />
          </div>
        ) : current.type?.startsWith("image/") ? (
          // eslint-disable-next-line @next/next/no-img-element -- blob URL, not optimizable
          <img
            src={current.url}
            alt={fileName}
            className="mx-auto max-h-[75vh] object-contain p-4"
          />
        ) : (
          <iframe
            src={current.url}
            title={fileName}
            className="absolute inset-0 size-full min-h-[60vh] bg-white"
          />
        )}
      </div>
    </div>
  );
}
