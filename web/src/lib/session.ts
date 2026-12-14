"use client";

import { useEffect, useSyncExternalStore } from "react";
import type { AuthResponse, SessionInfo } from "@/lib/api/types";

export type Role = "Proveedor" | "Minera" | "Admin";

export type Session = {
  email: string;
  displayName: string;
  role: Role;
  organizationId: string | null;
  expiresAt: string | null;
};

type Snapshot = { session: Session | null; ready: boolean };

const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5200";
const listeners = new Set<() => void>();

let state: Snapshot = { session: null, ready: false };
let inflight: Promise<void> | null = null;
let expired = false;

const SERVER_SNAPSHOT: Snapshot = { session: null, ready: false };

function setState(next: Snapshot) {
  state = next;
  listeners.forEach((listener) => listener());
}

function toSession(
  info: Pick<
    AuthResponse | SessionInfo,
    "email" | "displayName" | "role" | "organizationId" | "expiresAt"
  >,
): Session {
  return {
    email: info.email,
    displayName: info.displayName,
    role: info.role as Role,
    organizationId: info.organizationId ?? null,
    expiresAt: info.expiresAt ?? null,
  };
}

/** Hydrates session metadata from the HttpOnly cookie via GET /api/v1/auth/me (never reads or stores the JWT). */
export function ensureSession(): Promise<void> {
  if (typeof window === "undefined") return Promise.resolve();
  if (state.ready) return Promise.resolve();
  if (inflight) return inflight;

  inflight = fetch(`${API_URL}/api/v1/auth/me`, { credentials: "include" })
    .then(async (res) => {
      if (!res.ok) {
        setState({ session: null, ready: true });
        return;
      }
      const data = (await res.json()) as SessionInfo;
      expired = false;
      setState({ session: toSession(data), ready: true });
    })
    .catch(() => {
      setState({ session: null, ready: true });
    })
    .finally(() => {
      inflight = null;
    });

  return inflight;
}

export function getSession(): Session | null {
  return state.session;
}

export function saveSession(auth: AuthResponse | SessionInfo) {
  expired = false;
  setState({ session: toSession(auth), ready: true });
}

/** True when the last logout came from a 401 (expired or revoked cookie). */
export const sessionExpired = () => expired;

export function clearSession(reason: "logout" | "expired" = "logout") {
  expired = reason === "expired";
  setState({ session: null, ready: true });
}

export async function logoutSession() {
  try {
    await fetch(`${API_URL}/api/v1/auth/logout`, { method: "POST", credentials: "include" });
  } catch {
    // Even if the network call fails, clear local UI state.
  }
  clearSession("logout");
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  return () => {
    listeners.delete(listener);
  };
}

/** Current session and readiness flag; triggers /api/v1/auth/me once on mount. */
export function useSessionState(): Snapshot {
  const snapshot = useSyncExternalStore(
    subscribe,
    () => state,
    () => SERVER_SNAPSHOT,
  );
  useEffect(() => {
    if (!snapshot.ready) void ensureSession();
  }, [snapshot.ready]);
  return snapshot;
}

/** Current session; `null` on the server and while logged out. */
export function useSession(): Session | null {
  return useSessionState().session;
}

export function homeFor(role: Role): string {
  switch (role) {
    case "Proveedor":
      return "/proveedor/documentos";
    case "Minera":
      return "/minera/tablero";
    case "Admin":
      return "/admin/revision";
  }
}
