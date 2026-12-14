import createClient, { type Middleware } from "openapi-fetch";
import { clearSession, getSession } from "@/lib/session";
import type { paths } from "./schema";

export const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:5200";

/** Error with a user-facing Spanish message (ProblemDetails `detail` when available). */
export class ApiError extends Error {
  constructor(
    message: string,
    readonly status: number,
    readonly errors?: Record<string, string[]>,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

const auth: Middleware = {
  onRequest({ request }) {
    const session = getSession();
    if (session) request.headers.set("Authorization", `Bearer ${session.token}`);
    return request;
  },
  onResponse({ request, response }) {
    // The app shell reacts to the cleared session and redirects to /login.
    if (response.status === 401 && !new URL(request.url).pathname.includes("/auth/")) {
      clearSession("expired");
    }
    return response;
  },
};

export const api = createClient<paths>({ baseUrl: API_URL });
api.use(auth);

type ProblemDetails = { title?: string; detail?: string; errors?: Record<string, string[]> };

function toApiError(error: unknown, response: Response): ApiError {
  const problem = (error && typeof error === "object" ? error : {}) as ProblemDetails;
  const fallback =
    response.status === 403
      ? "No tenés permiso para ver esta información."
      : response.status === 404
        ? "No encontramos lo que buscabas."
        : response.status >= 500
          ? "Ocurrió un error inesperado. Probá de nuevo."
          : "No pudimos completar la operación.";
  const firstFieldError = problem.errors ? Object.values(problem.errors).flat()[0] : undefined;
  return new ApiError(
    problem.detail ?? firstFieldError ?? problem.title ?? fallback,
    response.status,
    problem.errors,
  );
}

/**
 * Awaits an openapi-fetch call and returns its data, or throws an ApiError with the
 * ProblemDetails message. Network failures become a friendly "cannot reach API" error.
 */
export async function unwrap<T>(
  call: Promise<{ data?: T; error?: unknown; response: Response }>,
): Promise<T> {
  let result: { data?: T; error?: unknown; response: Response };
  try {
    result = await call;
  } catch {
    throw new ApiError("No pudimos conectarnos con el servidor. Revisá tu conexión.", 0);
  }
  if (!result.response.ok) throw toApiError(result.error, result.response);
  return result.data as T;
}

export function errorMessage(error: unknown): string {
  if (error instanceof Error) return error.message;
  return "Ocurrió un error inesperado.";
}
