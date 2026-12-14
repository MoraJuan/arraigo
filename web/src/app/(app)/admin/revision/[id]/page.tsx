"use client";

import { useParams, useRouter } from "next/navigation";
import {
  DocumentHeader,
  DocumentSplit,
  useDocumentDetail,
} from "@/components/documents/document-detail-view";
import { FindingsList } from "@/components/findings-list";
import { ErrorState, PageSkeleton } from "@/components/states";
import { ReviewForm } from "./review-form";

export default function ReviewDocumentPage() {
  const { id } = useParams<{ id: string }>();
  const router = useRouter();
  const { data: doc, error, loading, reload } = useDocumentDetail(id, "any");

  if (loading) return <PageSkeleton />;
  if (error && !doc) return <ErrorState message={error} onRetry={reload} />;
  if (!doc) return null;

  return (
    <>
      <DocumentHeader doc={doc} backHref="/admin/revision" backLabel="Cola de revisión" />
      <DocumentSplit doc={doc} scope="any">
        {doc.processingError && <ErrorState message={doc.processingError} />}
        <ReviewForm key={doc.id} doc={doc} onDone={() => router.push("/admin/revision")} />
        <section className="space-y-3">
          <h2 className="section-title">Observaciones</h2>
          <FindingsList findings={doc.findings} />
        </section>
      </DocumentSplit>
    </>
  );
}
