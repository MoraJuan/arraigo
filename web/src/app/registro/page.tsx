"use client";

import { LoaderCircle } from "lucide-react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { AuthLayout } from "@/components/auth-layout";
import { ErrorState } from "@/components/states";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ApiError, api, errorMessage, unwrap } from "@/lib/api/client";
import { homeFor, saveSession, type Role } from "@/lib/session";

export default function RegisterPage() {
  const router = useRouter();
  const [form, setForm] = useState({ legalName: "", cuit: "", email: "", password: "" });
  const [error, setError] = useState<string | null>(null);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string[]>>({});
  const [pending, setPending] = useState(false);

  const set = (key: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) =>
    setForm((prev) => ({ ...prev, [key]: e.target.value }));

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setPending(true);
    setError(null);
    setFieldErrors({});
    try {
      const auth = await unwrap(
        api.POST("/api/v1/auth/register-proveedor", {
          body: { ...form, cuit: form.cuit.trim() },
        }),
      );
      saveSession(auth);
      router.replace(homeFor(auth.role as Role));
    } catch (err) {
      setError(errorMessage(err));
      if (err instanceof ApiError && err.errors) setFieldErrors(err.errors);
      setPending(false);
    }
  }

  const fieldError = (name: string) =>
    Object.entries(fieldErrors).find(([key]) => key.toLowerCase() === name.toLowerCase())?.[1]?.[0];

  return (
    <AuthLayout>
      <div className="space-y-6">
        <div className="space-y-1">
          <h1 className="text-2xl font-semibold tracking-tight">Registrá tu empresa</h1>
          <p className="text-muted-foreground text-sm">
            Creá la cuenta de proveedor y después subí tu documentación.
          </p>
        </div>
        <form onSubmit={onSubmit} className="space-y-4">
          <Field id="legalName" label="Razón social" error={fieldError("legalName")}>
            <Input id="legalName" required value={form.legalName} onChange={set("legalName")} />
          </Field>
          <Field id="cuit" label="CUIT" error={fieldError("cuit")}>
            <Input
              id="cuit"
              required
              inputMode="numeric"
              placeholder="30-71482910-3"
              className="font-mono"
              value={form.cuit}
              onChange={set("cuit")}
            />
          </Field>
          <Field id="email" label="Email" error={fieldError("email")}>
            <Input
              id="email"
              type="email"
              autoComplete="email"
              required
              value={form.email}
              onChange={set("email")}
            />
          </Field>
          <Field id="password" label="Contraseña" error={fieldError("password")}>
            <Input
              id="password"
              type="password"
              autoComplete="new-password"
              required
              minLength={8}
              value={form.password}
              onChange={set("password")}
            />
          </Field>
          {error && <ErrorState message={error} />}
          <Button type="submit" className="w-full" disabled={pending}>
            {pending && <LoaderCircle className="animate-spin" strokeWidth={1.5} />}
            Crear cuenta
          </Button>
        </form>
        <p className="text-muted-foreground text-sm">
          ¿Ya tenés cuenta?{" "}
          <Link href="/login" className="text-brand font-medium hover:underline">
            Ingresá
          </Link>
        </p>
      </div>
    </AuthLayout>
  );
}

function Field({
  id,
  label,
  error,
  children,
}: {
  id: string;
  label: string;
  error?: string;
  children: React.ReactNode;
}) {
  return (
    <div className="space-y-2">
      <Label htmlFor={id}>{label}</Label>
      {children}
      {error && <p className="text-danger text-xs">{error}</p>}
    </div>
  );
}
