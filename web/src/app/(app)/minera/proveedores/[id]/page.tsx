"use client";

import { useParams } from "next/navigation";
import { SupplierDetailView } from "@/components/suppliers/supplier-detail-view";

export default function SupplierPage() {
  const { id } = useParams<{ id: string }>();
  return <SupplierDetailView id={id} base="minera" />;
}
