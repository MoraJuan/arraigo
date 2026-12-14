"use client";

import { useParams } from "next/navigation";
import { DocumentDetailView } from "@/components/documents/document-detail-view";

export default function MyDocumentPage() {
  const { id } = useParams<{ id: string }>();
  return (
    <DocumentDetailView
      id={id}
      scope="me"
      backHref="/proveedor/documentos"
      backLabel="Mis documentos"
    />
  );
}
