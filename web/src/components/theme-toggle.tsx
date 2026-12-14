"use client";

import { Moon, Sun } from "lucide-react";
import { useSyncExternalStore } from "react";
import { Button } from "@/components/ui/button";

const EVENT = "arraigo-theme";

function subscribe(listener: () => void) {
  window.addEventListener(EVENT, listener);
  return () => window.removeEventListener(EVENT, listener);
}

const isDark = () => document.documentElement.classList.contains("dark");

export function ThemeToggle({ withLabel = false }: { withLabel?: boolean }) {
  const dark = useSyncExternalStore(subscribe, isDark, () => false);

  function toggle() {
    const next = !isDark();
    document.documentElement.classList.toggle("dark", next);
    try {
      localStorage.setItem("arraigo-theme", next ? "dark" : "light");
    } catch {
      // ignore
    }
    window.dispatchEvent(new Event(EVENT));
  }

  const label = dark ? "Modo claro" : "Modo oscuro";
  return (
    <Button
      variant="outline"
      size={withLabel ? "sm" : "icon-sm"}
      onClick={toggle}
      aria-label={label}
      title={label}
      className="rounded-full"
    >
      {dark ? <Sun strokeWidth={1.5} /> : <Moon strokeWidth={1.5} />}
      {withLabel && <span className="hidden sm:inline">{label}</span>}
    </Button>
  );
}
