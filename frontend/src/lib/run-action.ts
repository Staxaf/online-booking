import 'server-only';

import { revalidatePath } from 'next/cache';
import { z } from 'zod';

import { settle } from '@/lib/api';
import type { ActionResult, DataActionResult } from '@/lib/types';

/**
 * Shared body of the Server Actions. Anyone can call an action with any arguments, so
 * the input is parsed again here before `send` passes it to the backend. The backend
 * itself checks who may do what.
 */
export async function runAction<S extends z.ZodType>(
  schema: S,
  input: unknown,
  send: (input: z.output<S>) => Promise<unknown>,
): Promise<ActionResult> {
  const parsed = schema.safeParse(input);
  if (!parsed.success) {
    return {
      ok: false,
      message: 'Validation failed',
      status: 400,
      errors: z.flattenError(parsed.error).fieldErrors,
    };
  }

  const result = await settle(send(parsed.data));
  if (!result.ok) {
    const { message, status, errors } = result.error;
    return { ok: false, message, status, errors };
  }

  // Refreshes the current page and the header with the new data.
  revalidatePath('/', 'layout');
  return { ok: true };
}

/**
 * Shared body of the Server Actions that return data (such as the cost preview). Behaves
 * like <see cref="runAction"/> but hands the payload of a successful call to the caller.
 */
export async function runDataAction<S extends z.ZodType, T>(
  schema: S,
  input: unknown,
  send: (input: z.output<S>) => Promise<T>,
  options: { revalidate?: boolean } = {},
): Promise<DataActionResult<T>> {
  const parsed = schema.safeParse(input);
  if (!parsed.success) {
    return {
      ok: false,
      message: 'Validation failed',
      status: 400,
      errors: z.flattenError(parsed.error).fieldErrors,
    };
  }

  const result = await settle(send(parsed.data));
  if (!result.ok) {
    const { message, status, errors } = result.error;
    return { ok: false, message, status, errors };
  }

  if (options.revalidate) {
    revalidatePath('/', 'layout');
  }
  return { ok: true, data: result.data };
}
