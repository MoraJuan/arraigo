import { Check, X } from "lucide-react";
import type { ReactNode } from "react";
import { Wordmark } from "@/components/brand";
import { ThemeToggle } from "@/components/theme-toggle";

/** Two-column layout for login and registration: product context left, form right. */
export function AuthLayout({ children }: { children: ReactNode }) {
  return (
    <div className="grid min-h-dvh lg:grid-cols-[1.1fr_1fr]">
      <aside className="bg-card relative hidden flex-col justify-between border-r p-10 lg:flex">
        <Wordmark className="text-lg" />
        <div className="max-w-md space-y-6">
          <p className="section-title">Expediente vivo</p>
          <h2 className="text-3xl font-semibold tracking-tight text-balance">
            Precalificación de proveedores mineros de San Juan.
          </h2>
          <p className="text-muted-foreground">
            La IA lee la documentación, valida que sea coherente y el motor de reglas dice, con el
            motivo, si el proveedor es local para la Ley 2827-M y para el RIGI.
          </p>
          <div className="bg-background overflow-hidden rounded-xl border text-sm">
            <div className="border-danger/20 bg-danger/8 flex items-center justify-between border-b px-4 py-2.5">
              <span className="font-medium">Local San Juan</span>
              <span className="bg-danger rounded px-1.5 py-0.5 text-[10px] font-bold text-white">
                NO CUMPLE
              </span>
            </div>
            <ul className="space-y-2 px-4 py-3">
              <li className="flex items-center gap-2">
                <Check className="text-success size-4" strokeWidth={2} />
                Tributa Ingresos Brutos en San Juan
              </li>
              <li className="flex items-center gap-2">
                <X className="text-danger size-4" strokeWidth={2} />
                Empleados residentes: <span className="font-mono">64% de 80%</span>
              </li>
            </ul>
          </div>
        </div>
        <p className="text-muted-foreground text-xs">
          Proyecto de portfolio. Todos los datos son ficticios.
        </p>
      </aside>
      <main className="relative flex flex-col items-center justify-center px-4 py-12">
        <div className="absolute top-4 right-4">
          <ThemeToggle />
        </div>
        <div className="w-full max-w-sm">
          <Wordmark className="mb-8 text-lg lg:hidden" />
          {children}
        </div>
      </main>
    </div>
  );
}
