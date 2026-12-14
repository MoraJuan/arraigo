import type { MonthlyPoint } from "@/lib/api/types";
import { formatMoneyCompact, formatMonth, formatPct } from "@/lib/format";

const W = 720;
const H = 260;
const PAD = { top: 16, right: 16, bottom: 28, left: 40 };
const innerW = W - PAD.left - PAD.right;
const innerH = H - PAD.top - PAD.bottom;

type Series = {
  key: "sanJuanPct" | "rigiPct";
  label: string;
  color: string;
  target?: number;
};

/** Monthly evolution of the local purchase % for both regimes, with dashed target lines. */
export function MonthlyChart({
  points,
  sanJuanTarget,
  rigiTarget,
  currency = "ARS",
}: {
  points: MonthlyPoint[];
  sanJuanTarget: number;
  rigiTarget?: number;
  currency?: string;
}) {
  const series: Series[] = [
    { key: "sanJuanPct", label: "Compras San Juan", color: "var(--brand)", target: sanJuanTarget },
  ];
  if (rigiTarget !== undefined)
    series.push({
      key: "rigiPct",
      label: "RIGI (bienes y obras)",
      color: "var(--chart-2)",
      target: rigiTarget,
    });

  const n = points.length;
  const x = (i: number) => PAD.left + (n <= 1 ? innerW / 2 : (i * innerW) / (n - 1));
  const y = (v: number) => PAD.top + innerH - (Math.max(0, Math.min(100, v)) / 100) * innerH;
  const maxTotal = Math.max(1, ...points.map((p) => p.total));
  const barW = Math.max(4, Math.min(28, innerW / Math.max(n, 1) - 10));

  function path(key: Series["key"]) {
    let d = "";
    let open = false;
    points.forEach((p, i) => {
      const v = p[key];
      if (v === null) {
        open = false;
        return;
      }
      d += `${open ? "L" : "M"}${x(i).toFixed(1)},${y(v).toFixed(1)}`;
      open = true;
    });
    return d;
  }

  return (
    <figure className="space-y-3">
      <svg
        viewBox={`0 0 ${W} ${H}`}
        className="h-auto w-full"
        role="img"
        aria-label="Evolución mensual del porcentaje de compras locales"
      >
        {[0, 25, 50, 75, 100].map((tick) => (
          <g key={tick}>
            <line
              x1={PAD.left}
              x2={W - PAD.right}
              y1={y(tick)}
              y2={y(tick)}
              stroke="var(--border)"
              strokeWidth={1}
            />
            <text
              x={PAD.left - 8}
              y={y(tick)}
              textAnchor="end"
              dominantBaseline="middle"
              className="fill-muted-foreground font-mono text-[10px]"
            >
              {tick}%
            </text>
          </g>
        ))}

        {/* Monthly purchase volume as faint bars (relative scale). */}
        {points.map((p, i) => {
          const h = (p.total / maxTotal) * innerH * 0.35;
          return (
            <rect
              key={`bar-${p.month}`}
              x={x(i) - barW / 2}
              y={PAD.top + innerH - h}
              width={barW}
              height={h}
              rx={2}
              fill="var(--track)"
            >
              <title>{`${formatMonth(p.month)}: ${formatMoneyCompact(p.total, currency)} comprados`}</title>
            </rect>
          );
        })}

        {series.map(
          (s) =>
            s.target !== undefined && (
              <g key={`target-${s.key}`}>
                <line
                  x1={PAD.left}
                  x2={W - PAD.right}
                  y1={y(s.target)}
                  y2={y(s.target)}
                  stroke={s.color}
                  strokeWidth={1.25}
                  strokeDasharray="5 4"
                  opacity={0.8}
                />
                <text
                  x={W - PAD.right}
                  y={y(s.target) - 5}
                  textAnchor="end"
                  className="font-mono text-[10px] font-medium"
                  fill={s.color}
                >
                  META {s.target}%
                </text>
              </g>
            ),
        )}

        {series.map((s) => (
          <g key={s.key}>
            <path
              d={path(s.key)}
              fill="none"
              stroke={s.color}
              strokeWidth={2}
              strokeLinejoin="round"
              strokeLinecap="round"
            />
            {points.map((p, i) => {
              const v = p[s.key];
              if (v === null) return null;
              return (
                <circle
                  key={`${s.key}-${p.month}`}
                  cx={x(i)}
                  cy={y(v)}
                  r={3.5}
                  fill="var(--card)"
                  stroke={s.color}
                  strokeWidth={2}
                >
                  <title>{`${s.label} · ${formatMonth(p.month)}: ${formatPct(v)}`}</title>
                </circle>
              );
            })}
          </g>
        ))}

        {points.map((p, i) => (
          <text
            key={`label-${p.month}`}
            x={x(i)}
            y={H - 8}
            textAnchor="middle"
            className="fill-muted-foreground text-[10px]"
          >
            {formatMonth(p.month)}
          </text>
        ))}
      </svg>
      <figcaption className="text-muted-foreground flex flex-wrap gap-x-5 gap-y-1 text-xs">
        {series.map((s) => (
          <span key={s.key} className="inline-flex items-center gap-1.5">
            <span className="h-0.5 w-4 rounded" style={{ background: s.color }} />
            {s.label}
          </span>
        ))}
        <span className="inline-flex items-center gap-1.5">
          <span className="bg-track size-2.5 rounded-sm" />
          Volumen comprado
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="border-foreground/60 w-4 border-t border-dashed" />
          Meta
        </span>
      </figcaption>
    </figure>
  );
}
