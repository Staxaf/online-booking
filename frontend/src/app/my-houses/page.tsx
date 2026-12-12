import { Suspense } from 'react';
import type { Metadata } from 'next';
import Link from 'next/link';

import { RequireOwner } from '@/components/auth/require-owner';
import { OwnerHousesTable } from '@/components/houses/owner-houses-table';
import { EmptyState } from '@/components/shared/empty-state';
import { LoadingState } from '@/components/shared/loading-state';
import { Page } from '@/components/shared/page';
import { PageHeader } from '@/components/shared/page-header';
import { ErrorAlert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { settle } from '@/lib/api';
import { getMyHouses } from '@/lib/queries';
import { getCurrentUser } from '@/lib/session';

export const metadata: Metadata = { title: 'My houses' };

async function OwnerHouses() {
  const [user, houses] = await Promise.all([getCurrentUser(), settle(getMyHouses())]);

  if (!houses.ok) {
    return <ErrorAlert>{houses.error.message}</ErrorAlert>;
  }

  return (
    <Page>
      <PageHeader title="My houses" subtitle={`Houses listed by ${user?.name}.`}>
        <Button asChild>
          <Link href="/my-houses/new">+ Add house</Link>
        </Button>
      </PageHeader>

      {houses.data.length === 0 ? (
        <EmptyState>
          <p>You have not listed any houses yet.</p>
          <Button asChild>
            <Link href="/my-houses/new">Create the first one</Link>
          </Button>
        </EmptyState>
      ) : (
        <OwnerHousesTable houses={houses.data} />
      )}
    </Page>
  );
}

export default function MyHousesPage() {
  return (
    <RequireOwner path="/my-houses">
      <Suspense fallback={<LoadingState />}>
        <OwnerHouses />
      </Suspense>
    </RequireOwner>
  );
}
