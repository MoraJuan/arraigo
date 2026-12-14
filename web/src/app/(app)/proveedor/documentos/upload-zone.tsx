"use client";

import { FileUp, LoaderCircle } from "lucide-react";
import { useRef, useState, type DragEvent } from "react";
import { ErrorState } from "@/components/states";
import { Button } from "@/components/ui/button";
import { Label } from "@/components/ui/label";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { api, errorMessage, unwrap } from "@/lib/api/client";
import type { DocumentSummary, DocumentType } from "@/lib/api/types";
import { DOCUMENT_TYPES, documentTypeLabel } from "@/lib/labels";
import { cn } from "@/lib/utils";

const MAX_BYTES = 10 * 1024 * 1024;
const ACCEPTED = ["application/pdf", "image/jpeg", "image/png"];

/** "Constancia de…" → "constancia de…", but keeps acronyms like "DDJJ". */
const lowerFirst = (text: string) =>
  /^[A-ZÁÉÍÓÚ][a-záéíóú]/.test(text) ? text.charAt(0).toLowerCase() + text.slice(1) : text;

export function UploadZone({
  type,
  onTypeChange,
  onUploaded,
}: {
  type: DocumentType;
  onTypeChange: (type: DocumentType) => void;
  onUploaded: (doc: DocumentSummary) => void;
}) {
  const input = useRef<HTMLInputElement>(null);
  const [dragging, setDragging] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function upload(file: File) {
    setError(null);
    if (!ACCEPTED.includes(file.type)) {
      setError("El archivo tiene que ser PDF, JPG o PNG.");
      return;
    }
    if (file.size > MAX_BYTES) {
      setError("El archivo supera el máximo de 10 MB.");
      return;
    }
    const form = new FormData();
    form.append("tipo", type);
    form.append("archivo", file);
    setUploading(true);
    try {
      const doc = await unwrap(
        api.POST("/api/v1/me/documentos", { body: {}, bodySerializer: () => form }),
      );
      onUploaded(doc);
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setUploading(false);
      if (input.current) input.current.value = "";
    }
  }

  function onDrop(event: DragEvent) {
    event.preventDefault();
    setDragging(false);
    const file = event.dataTransfer.files[0];
    if (file && !uploading) void upload(file);
  }

  return (
    <div id="carga" className="scroll-mt-20 space-y-3">
      <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
        <Label htmlFor="tipo" className="text-sm font-medium">
          Cargar documento
        </Label>
        <Select value={type} onValueChange={(value) => onTypeChange(value as DocumentType)}>
          <SelectTrigger id="tipo" className="bg-card w-full sm:w-72">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {DOCUMENT_TYPES.map((t) => (
              <SelectItem key={t} value={t}>
                {documentTypeLabel[t]}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>
      <div
        onDragOver={(e) => {
          e.preventDefault();
          setDragging(true);
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={onDrop}
        className={cn(
          "bg-card/60 flex flex-col items-center gap-3 rounded-xl border-2 border-dashed px-6 py-10 text-center transition-colors",
          dragging && "border-brand bg-brand/5",
        )}
      >
        {uploading ? (
          <LoaderCircle className="text-brand size-8 animate-spin" strokeWidth={1.5} />
        ) : (
          <FileUp className="text-muted-foreground size-8" strokeWidth={1.5} />
        )}
        <div className="space-y-1">
          <p className="font-medium">
            {uploading
              ? "Subiendo…"
              : `Subí tu ${lowerFirst(documentTypeLabel[type])} para empezar`}
          </p>
          <p className="text-muted-foreground text-xs">
            Arrastralo acá o elegilo desde tu equipo. PDF, JPG o PNG, hasta 10 MB.
          </p>
        </div>
        <input
          ref={input}
          type="file"
          accept=".pdf,.jpg,.jpeg,.png,application/pdf,image/jpeg,image/png"
          className="sr-only"
          id="archivo"
          onChange={(e) => {
            const file = e.target.files?.[0];
            if (file) void upload(file);
          }}
        />
        <Button
          type="button"
          variant="outline"
          size="sm"
          disabled={uploading}
          onClick={() => input.current?.click()}
        >
          Elegir archivo
        </Button>
      </div>
      {error && <ErrorState message={error} />}
    </div>
  );
}
