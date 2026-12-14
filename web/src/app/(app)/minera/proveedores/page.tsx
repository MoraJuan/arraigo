import type { Metadata } from "next";
import { Suspense } from "react";
import { TableSkeleton } from "@/components/states";
import { SuppliersListView } from "@/components/suppliers/suppliers-list-view";

export const metadata: Metadata = { title: "Proveedores" };

export default function MiningSuppliersPage() {
  return (
    <Suspense fallback={<TableSkeleton rows={8} />}>
      <SuppliersListView base="/minera/proveedores" />
    </Suspense>
  );
}
