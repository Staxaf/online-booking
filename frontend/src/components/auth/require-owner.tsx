import type { ReactNode } from 'react';
import { redirect } from 'next/navigation';

import { MessageCard } from '@/components/shared/message-card';
import { getCurrentUser } from '@/lib/session';

interface RequireOwnerProps {
  /** Path of the guarded page, to come back to after signing in. */
  path: string;
  children: ReactNode;
}

/**
 * Guard for owner screens: unauthenticated visitors are sent to the login page, guests
 * get an explaining screen. Load the page's data inside `children`, not next to this
 * component, so that nothing is requested for anyone else.
 */
export async function RequireOwner({ path, children }: RequireOwnerProps) {
  const user = await getCurrentUser();

  if (!user) {
    redirect(`/login?next=${encodeURIComponent(path)}`);
  }

  if (user.role !== 'Owner') {
    return (
      <MessageCard
        title="House owners only"
        message="This area manages your own houses and is available to accounts registered as owners. Your account is a guest account — you can browse and book houses instead."
      />
    );
  }

  return children;
}
