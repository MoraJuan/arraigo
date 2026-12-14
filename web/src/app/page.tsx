"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { LogoMark } from "@/components/brand";
import { homeFor, useSessionState } from "@/lib/session";

export default function Home() {
  const { session, ready } = useSessionState();
  const router = useRouter();

  useEffect(() => {
    if (!ready) return;
    router.replace(session ? homeFor(session.role) : "/login");
  }, [ready, session, router]);

  return (
    <div className="grid min-h-dvh place-items-center">
      <LogoMark className="size-10 animate-pulse text-lg" />
    </div>
  );
}
