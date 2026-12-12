import 'server-only';

import { cookies } from 'next/headers';

import type { ErrorBody, FieldErrors } from '@/lib/types';

// Thin fetch wrapper around the backend API, used only on the server. It attaches the
// JWT from the session cookie as a Bearer header and turns error responses
// ( { message, errors: { field: [...] } } ) into an ApiError.

export const SESSION_COOKIE = 'online-booking-token';

const BACKEND_URL = process.env.BACKEND_URL ?? 'http://localhost:5000';

export class ApiError extends Error {
  constructor(
    message: string,
    /** HTTP status, or 0 when the backend could not be reached. */
    readonly status: number,
    readonly errors: FieldErrors = {},
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE';
  body?: unknown;
  formData?: FormData;
}

export async function api<T>(
  path: string,
  { method = 'GET', body, formData }: RequestOptions = {},
): Promise<T> {
  const headers: Record<string, string> = {};
  const token = (await cookies()).get(SESSION_COOKIE)?.value;
  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }
  if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  let response: Response;
  try {
    response = await fetch(`${BACKEND_URL}${path}`, {
      method,
      headers,
      body: formData ?? (body !== undefined ? JSON.stringify(body) : undefined),
      cache: 'no-store',
    });
  } catch (error) {
    console.error(`${method} ${path} failed:`, error);
    throw new ApiError('The server cannot be reached. Please try again later.', 0);
  }

  if (response.status === 204) {
    return null as T;
  }

  const data: unknown = await response.json().catch(() => null);
  if (!response.ok) {
    const error = data as ErrorBody | null;
    throw new ApiError(
      error?.message ?? `Request failed (${response.status}).`,
      response.status,
      error?.errors ?? {},
    );
  }

  return data as T;
}

export type Settled<T> = { ok: true; data: T } | { ok: false; error: ApiError };

/**
 * Waits for an API call and returns its error instead of throwing it. Anything other
 * than an ApiError (such as Next's own control-flow errors) is rethrown.
 */
export async function settle<T>(request: Promise<T>): Promise<Settled<T>> {
  try {
    return { ok: true, data: await request };
  } catch (error) {
    if (error instanceof ApiError) {
      return { ok: false, error };
    }
    throw error;
  }
}
