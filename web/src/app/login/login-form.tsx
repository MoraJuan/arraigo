"use client";

import { LoaderCircle } from "lucide-react";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState, type FormEvent } from "react";
import { ErrorState } from "@/components/states";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { api, errorMessage, unwrap } from "@/lib/api/client";
import { homeFor, saveSession, type Role } from "@/lib/session";

const DEMO_USERS: { email: string; role: string }[] = [
  { email: "proveedor@demo.com", role: "Proveedor" },
  { email: "minera@demo.com", role: "Minera" },
  { email: "admin@demo.com", role: "Administración" },
];
const DEMO_PASSWORD = "Demo1234!";

export function LoginForm() {
  const router = useRouter();
  const params = useSearchParams();
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setPending(true);
    setError(null);
    try {
      const auth = await unwrap(api.POST("/api/v1/auth/login", { body: { email, password } }));
      saveSession(auth);
      const next = params.get("next");
      const home = homeFor(auth.role as Role);
      const prefix = home.split("/")[1];
      router.replace(next && next.startsWith(`/${prefix}`) ? next : home);
    } catch (err) {
      setError(errorMessage(err));
      setPending(false);
    }
  }

  return (
    <div className="space-y-6">
      <div className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight">Ingresá a tu cuenta</h1>
        <p className="text-muted-foreground text-sm">
          Usá tu email y contraseña para entrar al expediente.
        </p>
      </div>

      {params.get("expirada") && !error && (
        <p className="border-warning/30 bg-warning/10 rounded-lg border p-3 text-sm">
          Tu sesión expiró. Volvé a ingresar.
        </p>
      )}

      <form onSubmit={onSubmit} className="space-y-4">
        <div className="space-y-2">
          <Label htmlFor="email">Email</Label>
          <Input
            id="email"
            type="email"
            autoComplete="email"
            required
            value={email}
            onChange={(e) => setEmail(e.target.value)}
          />
        </div>
        <div className="space-y-2">
          <Label htmlFor="password">Contraseña</Label>
          <Input
            id="password"
            type="password"
            autoComplete="current-password"
            required
            value={password}
            onChange={(e) => setPassword(e.target.value)}
          />
        </div>
        {error && <ErrorState message={error} />}
        <Button type="submit" className="w-full" disabled={pending}>
          {pending && <LoaderCircle className="animate-spin" strokeWidth={1.5} />}
          Ingresar
        </Button>
      </form>

      <p className="text-muted-foreground text-sm">
        ¿Sos proveedor y no tenés cuenta?{" "}
        <Link href="/registro" className="text-brand font-medium hover:underline">
          Registrá tu empresa
        </Link>
      </p>

      <div className="bg-card rounded-xl border p-4">
        <p className="section-title mb-3">Usuarios de demo</p>
        <ul className="space-y-1">
          {DEMO_USERS.map((user) => (
            <li key={user.email}>
              <button
                type="button"
                onClick={() => {
                  setEmail(user.email);
                  setPassword(DEMO_PASSWORD);
                }}
                className="hover:bg-muted flex w-full items-center justify-between rounded-md px-2 py-1.5 text-left text-sm"
              >
                <span className="font-mono text-xs">{user.email}</span>
                <span className="text-muted-foreground text-xs">{user.role}</span>
              </button>
            </li>
          ))}
        </ul>
        <p className="text-muted-foreground mt-3 text-xs">
          Contraseña: <span className="text-foreground font-mono">{DEMO_PASSWORD}</span>. Tocá un
          usuario para completar el formulario.
        </p>
      </div>
    </div>
  );
}
