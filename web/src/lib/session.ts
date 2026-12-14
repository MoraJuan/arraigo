"use client";

import { useSyncExternalStore } from "react";
import type { AuthResponse } from "@/lib/api/types";

export type Role = "Proveedor" | "Minera" | "Admin";

export type Session = Omit<AuthResponse, "role"> & { role: Role };

const KEY = "arraigo-session";
const listeners = new Set<() => void>();

let cachedRaw: string | null = null;
let cachedSession: Session | null = null;

function readRaw(): string | null {
  try {
    return window.localStorage.getItem(KEY);
  } catch {
    return null;
  }
}

function parse(raw: string | null): Session | null {
  if (!raw) return null;
  try {
    const session = JSON.parse(raw) as Session;
    if (!session.token || new Date(session.expiresAt).getTime() <= Date.now()) return null;
    return session;
  } catch {
    return null;
  }
}

export function getSession(): Session | null {
  if (typeof window === "undefined") return null;
  const raw = readRaw();
  if (raw !== cachedRaw) {
    cachedRaw = raw;
    cachedSession = parse(raw);
  }
  return cachedSession;
}

function notify() {
  listeners.forEach((listener) => listener());
}

export function saveSession(auth: AuthResponse) {
  try {
    window.localStorage.setItem(KEY, JSON.stringify(auth));
  } catch {
    // Storage unavailable (private mode): the session lives only until reload.
    cachedRaw = JSON.stringify(auth);
    cachedSession = parse(cachedRaw);
  }
  notify();
}

let expired = false;

/** True when the last logout came from a 401 (expired or revoked token). */
export const sessionExpired = () => expired;

export function clearSession(reason: "logout" | "expired" = "logout") {
  expired = reason === "expired";
  try {
    window.localStorage.removeItem(KEY);
  } catch {
    // ignore
  }
  cachedRaw = null;
  cachedSession = null;
  notify();
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  const onStorage = (event: StorageEvent) => {
    if (event.key === KEY) listener();
  };
  window.addEventListener("storage", onStorage);
  return () => {
    listeners.delete(listener);
    window.removeEventListener("storage", onStorage);
  };
}

const noopSubscribe = () => () => {};

/** Current session; `null` on the server and while logged out. */
export function useSession(): Session | null {
  return useSyncExternalStore(subscribe, getSession, () => null);
}

/** `false` during SSR and hydration, `true` once running in the browser. */
export function useHydrated(): boolean {
  return useSyncExternalStore(
    noopSubscribe,
    () => true,
    () => false,
  );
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
