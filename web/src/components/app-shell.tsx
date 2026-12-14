"use client";

import {
  BellRing,
  BookOpenText,
  FlaskConical,
  Building2,
  ChartLine,
  ClipboardCheck,
  FolderOpen,
  History,
  Landmark,
  LogOut,
  Radar,
  ReceiptText,
  Scale,
  Search,
  Users,
  type LucideIcon,
} from "lucide-react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useEffect, useRef, type ReactNode } from "react";
import { LogoMark } from "@/components/brand";
import { ThemeToggle } from "@/components/theme-toggle";
import { Button } from "@/components/ui/button";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Skeleton } from "@/components/ui/skeleton";
import { homeFor, logoutSession, sessionExpired, useSessionState, type Role } from "@/lib/session";
import { SessionReadyContext } from "@/lib/session-ready";
import { cn } from "@/lib/utils";

type NavItem = { href: string; label: string; icon: LucideIcon };

const NAV: Record<Role, NavItem[]> = {
  Proveedor: [
    { href: "/proveedor/documentos", label: "Expediente", icon: FolderOpen },
    { href: "/proveedor/estado", label: "Regímenes", icon: Scale },
    { href: "/proveedor/empresa", label: "Empresa", icon: Building2 },
  ],
  Minera: [
    { href: "/minera/tablero", label: "Tablero", icon: ChartLine },
    { href: "/minera/proveedores", label: "Proveedores", icon: Users },
    { href: "/minera/ordenes", label: "Órdenes", icon: ReceiptText },
    { href: "/minera/alertas", label: "Alertas", icon: BellRing },
  ],
  Admin: [
    { href: "/admin/revision", label: "Revisión", icon: ClipboardCheck },
    { href: "/admin/proveedores", label: "Proveedores", icon: Users },
    { href: "/admin/mineras", label: "Mineras", icon: Landmark },
    { href: "/admin/senales", label: "Señales", icon: Radar },
    { href: "/admin/reglas", label: "Reglas", icon: BookOpenText },
    { href: "/admin/simulador", label: "Simulador", icon: FlaskConical },
    { href: "/admin/auditoria", label: "Auditoría", icon: History },
  ],
};

const ROLE_LABEL: Record<Role, string> = {
  Proveedor: "Proveedor",
  Minera: "Minera",
  Admin: "Administración",
};

function requiredRole(pathname: string): Role | null {
  if (pathname.startsWith("/proveedor")) return "Proveedor";
  if (pathname.startsWith("/minera")) return "Minera";
  if (pathname.startsWith("/admin")) return "Admin";
  return null;
}

/** Base path for supplier search, per role (Proveedor cannot search other suppliers). */
export function suppliersBase(role: Role): string | null {
  if (role === "Minera") return "/minera/proveedores";
  if (role === "Admin") return "/admin/proveedores";
  return null;
}

export function AppShell({ children }: { children: ReactNode }) {
  const { session, ready } = useSessionState();
  const pathname = usePathname();
  const router = useRouter();
  const required = requiredRole(pathname);
  const allowed = !!session && (!required || session.role === required);

  useEffect(() => {
    if (!ready) return;
    if (!session)
      router.replace(
        `/login?next=${encodeURIComponent(pathname)}${sessionExpired() ? "&expirada=1" : ""}`,
      );
    else if (required && session.role !== required) router.replace(homeFor(session.role));
  }, [ready, session, required, pathname, router]);

  async function handleLogout() {
    await logoutSession();
    router.replace("/login");
  }

  if (!ready || !session || !allowed)
    return (
      <SessionReadyContext.Provider value={false}>
        <ShellSkeleton>{children}</ShellSkeleton>
      </SessionReadyContext.Provider>
    );

  const nav = NAV[session.role];

  return (
    <SessionReadyContext.Provider value={true}>
      <div className="min-h-dvh md:pl-[76px]">
        {/* Desktop sidebar */}
        <aside className="bg-card fixed inset-y-0 left-0 z-30 hidden w-[76px] flex-col items-center border-r py-3 md:flex">
          <Link href={homeFor(session.role)} aria-label="Arraigo, inicio" className="mb-5">
            <LogoMark className="size-9 text-base" />
          </Link>
          <nav className="flex flex-1 flex-col items-center gap-1" aria-label="Secciones">
            {nav.map((item) => (
              <NavLink key={item.href} item={item} active={pathname.startsWith(item.href)} />
            ))}
          </nav>
          <Button
            variant="ghost"
            size="icon"
            aria-label="Cerrar sesión"
            title="Cerrar sesión"
            onClick={() => void handleLogout()}
          >
            <LogOut strokeWidth={1.5} />
          </Button>
        </aside>

        {/* Top bar */}
        <header className="bg-background/90 sticky top-0 z-20 flex h-14 items-center gap-3 border-b px-4 backdrop-blur md:px-8">
          <Link href={homeFor(session.role)} className="md:hidden" aria-label="Arraigo, inicio">
            <LogoMark />
          </Link>
          <SupplierSearch base={suppliersBase(session.role)} />
          <div className="ml-auto flex items-center gap-2">
            <ThemeToggle />
            <UserMenu
              name={session.displayName}
              email={session.email}
              role={session.role}
              onLogout={() => void handleLogout()}
            />
          </div>
        </header>

        <main className="mx-auto w-full max-w-6xl px-4 pt-7 pb-24 md:px-8 md:pb-12">
          {children}
        </main>

        {/* Mobile bottom bar */}
        <nav
          aria-label="Secciones"
          className="bg-card fixed inset-x-0 bottom-0 z-30 flex justify-around border-t px-1 pt-1 pb-[max(env(safe-area-inset-bottom),0.25rem)] md:hidden"
        >
          {nav.map((item) => (
            <NavLink key={item.href} item={item} active={pathname.startsWith(item.href)} />
          ))}
        </nav>
      </div>
    </SessionReadyContext.Provider>
  );
}

function NavLink({ item, active }: { item: NavItem; active: boolean }) {
  const Icon = item.icon;
  return (
    <Link
      href={item.href}
      aria-current={active ? "page" : undefined}
      className={cn(
        "text-muted-foreground hover:bg-muted/70 hover:text-foreground relative flex w-16 flex-col items-center gap-1 rounded-lg px-1 py-2 text-[10px] font-medium transition-colors",
        active && "bg-muted text-foreground",
      )}
    >
      <Icon className={cn("size-[18px]", active && "text-brand")} strokeWidth={1.6} />
      <span className="truncate">{item.label}</span>
    </Link>
  );
}

function SupplierSearch({ base }: { base: string | null }) {
  const router = useRouter();
  const input = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (!base) return;
    function onKey(event: KeyboardEvent) {
      if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "k") {
        event.preventDefault();
        input.current?.focus();
        input.current?.select();
      }
    }
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [base]);

  if (!base) return <div className="flex-1" />;

  return (
    <form
      role="search"
      className="relative w-full max-w-sm"
      onSubmit={(event) => {
        event.preventDefault();
        const q = input.current?.value.trim() ?? "";
        router.push(q ? `${base}?q=${encodeURIComponent(q)}` : base);
        input.current?.blur();
      }}
    >
      <Search
        className="text-muted-foreground pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2"
        strokeWidth={1.5}
      />
      <input
        ref={input}
        type="search"
        aria-label="Buscar proveedor o CUIT"
        placeholder="Buscar proveedor o CUIT…"
        className="bg-card placeholder:text-muted-foreground focus-visible:ring-ring/30 h-9 w-full rounded-lg border pr-16 pl-9 text-sm outline-none focus-visible:ring-[3px]"
      />
      <kbd className="bg-muted text-muted-foreground pointer-events-none absolute top-1/2 right-2 hidden -translate-y-1/2 rounded border px-1.5 py-0.5 font-mono text-[10px] sm:block">
        Ctrl+K
      </kbd>
    </form>
  );
}

function UserMenu({
  name,
  email,
  role,
  onLogout,
}: {
  name: string;
  email: string;
  role: Role;
  onLogout: () => void;
}) {
  const initials = name
    .split(/\s+/)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase())
    .join("");
  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" className="h-9 gap-2 rounded-full px-1.5 sm:pr-3">
          <span className="bg-muted grid size-7 place-items-center rounded-full text-xs font-semibold">
            {initials || "?"}
          </span>
          <span className="hidden text-left leading-tight sm:block">
            <span className="block text-xs font-medium">{name}</span>
            <span className="text-muted-foreground block text-[10px]">{ROLE_LABEL[role]}</span>
          </span>
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="w-56">
        <DropdownMenuLabel className="font-normal">
          <span className="block text-sm font-medium">{name}</span>
          <span className="text-muted-foreground block truncate text-xs">{email}</span>
        </DropdownMenuLabel>
        <DropdownMenuSeparator />
        <DropdownMenuItem onSelect={onLogout}>
          <LogOut strokeWidth={1.5} />
          Cerrar sesión
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  );
}

export function ShellSkeleton({ children }: { children?: ReactNode }) {
  return (
    <div className="min-h-dvh md:pl-[76px]">
      <aside className="bg-card fixed inset-y-0 left-0 hidden w-[76px] flex-col items-center gap-3 border-r py-3 md:flex">
        <Skeleton className="size-9" />
        <Skeleton className="mt-4 size-12" />
        <Skeleton className="size-12" />
        <Skeleton className="size-12" />
      </aside>
      <div className="flex h-14 items-center border-b px-4 md:px-8">
        <Skeleton className="h-9 w-full max-w-sm" />
      </div>
      <main className="mx-auto w-full max-w-6xl px-4 pt-7 pb-24 md:px-8 md:pb-12">
        {children ?? (
          <div className="space-y-4">
            <Skeleton className="h-7 w-64" />
            <Skeleton className="h-40 w-full" />
          </div>
        )}
      </main>
    </div>
  );
}
