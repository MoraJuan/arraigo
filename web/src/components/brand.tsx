import { cn } from "@/lib/utils";

/** Text wordmark: "Arraigo" with a terracotta mark. */
export function Wordmark({ className }: { className?: string }) {
  return (
    <span className={cn("inline-flex items-center gap-2 font-semibold tracking-tight", className)}>
      <LogoMark />
      Arraigo
    </span>
  );
}

export function LogoMark({ className }: { className?: string }) {
  return (
    <span
      aria-hidden
      className={cn(
        "bg-brand text-brand-foreground grid size-7 place-items-center rounded-md font-mono text-sm font-bold",
        className,
      )}
    >
      A
    </span>
  );
}
