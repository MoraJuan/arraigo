"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { LogoMark } from "@/components/brand";
import { homeFor, useHydrated, useSession } from "@/lib/session";

export default function Home() {
  const hydrated = useHydrated();
  const session = useSession();
  const router = useRouter();

  useEffect(() => {
    if (!hydrated) return;
    router.replace(session ? homeFor(session.role) : "/login");
  }, [hydrated, session, router]);

  return (
    <div className="grid min-h-dvh place-items-center">
      <LogoMark className="size-10 animate-pulse text-lg" />
    </div>
  );
}
