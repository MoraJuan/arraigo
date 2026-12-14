"use client";

import { useParams } from "next/navigation";
import { DocumentDetailView } from "@/components/documents/document-detail-view";

export default function SupplierDocumentPage() {
  const { id } = useParams<{ id: string }>();
  return (
    <DocumentDetailView
      id={id}
      scope="any"
      backHref={(doc) => `/minera/proveedores/${doc.supplierId}`}
      backLabel="Ficha del proveedor"
    />
  );
}
