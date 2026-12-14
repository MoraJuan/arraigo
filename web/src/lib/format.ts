const ars = new Intl.NumberFormat("es-AR", {
  style: "currency",
  currency: "ARS",
  maximumFractionDigits: 0,
});
const arsCompact = new Intl.NumberFormat("es-AR", {
  style: "currency",
  currency: "ARS",
  notation: "compact",
  maximumFractionDigits: 1,
});
const usd = new Intl.NumberFormat("es-AR", {
  style: "currency",
  currency: "USD",
  currencyDisplay: "code",
  maximumFractionDigits: 0,
});
const usdCompact = new Intl.NumberFormat("es-AR", {
  style: "currency",
  currency: "USD",
  currencyDisplay: "code",
  notation: "compact",
  maximumFractionDigits: 1,
});
const number = new Intl.NumberFormat("es-AR", { maximumFractionDigits: 1 });

export const formatMoney = (value: number, currency = "ARS") =>
  currency.toUpperCase() === "USD" ? usd.format(value) : ars.format(value);
export const formatMoneyCompact = (value: number, currency = "ARS") =>
  currency.toUpperCase() === "USD" ? usdCompact.format(value) : arsCompact.format(value);
export const formatNumber = (value: number) => number.format(value);

export function formatPct(value: number | null | undefined, digits = 1): string {
  if (value === null || value === undefined) return "—";
  return `${value.toLocaleString("es-AR", { maximumFractionDigits: digits })}%`;
}

/** Parses an ISO date-only string ("2026-12-14") as a local date, without timezone shift. */
export function parseDateOnly(value: string): Date {
  const [y, m, d] = value.slice(0, 10).split("-").map(Number);
  return new Date(y, m - 1, d);
}

export function formatDate(value: string | null | undefined): string {
  if (!value) return "—";
  const date = value.length <= 10 ? parseDateOnly(value) : new Date(value);
  return date.toLocaleDateString("es-AR", { day: "2-digit", month: "2-digit", year: "numeric" });
}

export function formatDateTime(value: string | null | undefined): string {
  if (!value) return "—";
  return new Date(value).toLocaleString("es-AR", {
    day: "2-digit",
    month: "2-digit",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
  });
}

const monthFmt = new Intl.DateTimeFormat("es-AR", { month: "short" });

/** "2026-03" → "mar 26". */
export function formatMonth(value: string): string {
  const [y, m] = value.split("-").map(Number);
  if (!y || !m) return value;
  return `${monthFmt.format(new Date(y, m - 1, 1)).replace(".", "")} ${String(y).slice(2)}`;
}

/** Days from today until an ISO date-only string (negative when past). */
export function daysUntil(value: string): number {
  const today = new Date();
  today.setHours(0, 0, 0, 0);
  return Math.round((parseDateOnly(value).getTime() - today.getTime()) / 86_400_000);
}

/** Parses numbers formatted by the API in es-AR ("64,5"). Returns null when not numeric. */
export function parseLocaleNumber(value: string | null | undefined): number | null {
  if (!value) return null;
  const normalized = value.trim().replace(/\./g, "").replace(",", ".");
  if (!/^-?\d+(\.\d+)?$/.test(normalized)) return null;
  return Number(normalized);
}

/** Formats a CUIT as 30-71482910-3 when it comes without dashes. */
export function formatCuit(value: string): string {
  const digits = value.replace(/\D/g, "");
  if (digits.length !== 11) return value;
  return `${digits.slice(0, 2)}-${digits.slice(2, 10)}-${digits.slice(10)}`;
}
