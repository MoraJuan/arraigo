"use client";

import { createContext, useContext } from "react";

/**
 * True once the app shell has a valid session with the role the route requires.
 * Data hooks wait for it, so pages can always render (Next.js validates every segment)
 * without firing requests before the auth guard has run.
 */
export const SessionReadyContext = createContext(true);

export const useSessionReady = () => useContext(SessionReadyContext);
