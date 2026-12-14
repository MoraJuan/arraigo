"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { errorMessage } from "@/lib/api/client";
import { useSessionReady } from "@/lib/session-ready";

type State<T> = { key: string | null; data?: T; error?: string };

export type ApiQuery<T> = {
  data: T | undefined;
  error: string | undefined;
  /** True until the first response for the current key arrives. */
  loading: boolean;
  reload: () => Promise<void>;
};

type Options = {
  /** Poll every n milliseconds (0 disables polling). */
  refreshMs?: number;
  /** Keep showing the previous key's data while the new key loads (filters, pagination). */
  keepPrevious?: boolean;
};

/**
 * Minimal data hook: fetches when `key` changes and optionally polls.
 * Pass `key = null` to skip fetching.
 */
export function useApi<T>(
  requestedKey: string | null,
  fetcher: () => Promise<T>,
  { refreshMs = 0, keepPrevious = false }: Options = {},
): ApiQuery<T> {
  const ready = useSessionReady();
  const key = ready ? requestedKey : null;
  const [state, setState] = useState<State<T>>({ key: null });
  const fetcherRef = useRef(fetcher);
  const seqRef = useRef(0);

  useEffect(() => {
    fetcherRef.current = fetcher;
  });

  const load = useCallback(async (forKey: string) => {
    const seq = ++seqRef.current;
    try {
      const data = await fetcherRef.current();
      if (seq === seqRef.current) setState({ key: forKey, data });
    } catch (error) {
      if (seq !== seqRef.current) return;
      setState((prev) => ({
        key: forKey,
        data: prev.key === forKey ? prev.data : undefined,
        error: errorMessage(error),
      }));
    }
  }, []);

  useEffect(() => {
    if (key === null) return;
    void load(key);
  }, [key, load]);

  useEffect(() => {
    if (key === null || refreshMs <= 0) return;
    const id = window.setInterval(() => void load(key), refreshMs);
    return () => window.clearInterval(id);
  }, [key, refreshMs, load]);

  const reload = useCallback(async () => {
    if (key !== null) await load(key);
  }, [key, load]);

  const current = key !== null && state.key === key;
  return {
    data: current || keepPrevious ? state.data : undefined,
    error: current ? state.error : undefined,
    loading: requestedKey !== null && !current && !(keepPrevious && state.data !== undefined),
    reload,
  };
}

/** Calls `callback` every `ms` milliseconds while `ms` is not null. */
export function useInterval(callback: () => void, ms: number | null) {
  const saved = useRef(callback);
  useEffect(() => {
    saved.current = callback;
  });
  useEffect(() => {
    if (ms === null) return;
    const id = window.setInterval(() => saved.current(), ms);
    return () => window.clearInterval(id);
  }, [ms]);
}
