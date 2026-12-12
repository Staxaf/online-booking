import 'server-only';

import { cache } from 'react';
import { cookies } from 'next/headers';

import { api, SESSION_COOKIE, settle } from '@/lib/api';
import type { AuthResponse, User } from '@/lib/types';

// The session is the backend's JWT in an httpOnly cookie, so browser code never sees it.

/** Stores the token. Cookies can only be changed from a Server Action. */
export async function startSession({ token, expiresInMinutes }: AuthResponse) {
  (await cookies()).set(SESSION_COOKIE, token, {
    httpOnly: true,
    sameSite: 'lax',
    secure: process.env.NODE_ENV === 'production',
    path: '/',
    maxAge: expiresInMinutes * 60,
  });
}

export async function endSession() {
  (await cookies()).delete(SESSION_COOKIE);
}

/** The signed-in account, or null. Requested at most once per page render. */
export const getCurrentUser = cache(async (): Promise<User | null> => {
  if (!(await cookies()).has(SESSION_COOKIE)) {
    return null;
  }
  const result = await settle(api<User>('/api/auth/me'));
  return result.ok ? result.data : null;
});
