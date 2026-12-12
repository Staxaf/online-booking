'use server';

import { revalidatePath } from 'next/cache';

import { api } from '@/lib/api';
import { runAction } from '@/lib/run-action';
import {
  loginSchema,
  registerSchema,
  type LoginInput,
  type RegisterInput,
} from '@/lib/schemas';
import { endSession, startSession } from '@/lib/session';
import type { ActionResult, AuthResponse } from '@/lib/types';

async function signIn(body: LoginInput) {
  await startSession(
    await api<AuthResponse>('/api/auth/login', { method: 'POST', body }),
  );
}

export async function login(input: LoginInput): Promise<ActionResult> {
  return runAction(loginSchema, input, signIn);
}

export async function register(input: RegisterInput): Promise<ActionResult> {
  return runAction(registerSchema, input, async (body) => {
    await api('/api/auth/register', { method: 'POST', body });
    // Registration returns the created account; log in right away to obtain a token.
    await signIn({ email: body.email, password: body.password });
  });
}

export async function logout() {
  await endSession();
  revalidatePath('/', 'layout');
}
