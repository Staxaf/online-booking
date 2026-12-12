import { Suspense } from 'react';
import type { Metadata } from 'next';

import { RequireOwner } from '@/components/auth/require-owner';
import { HouseForm } from '@/components/houses/house-form';
import { LoadingState } from '@/components/shared/loading-state';
import { ErrorAlert } from '@/components/ui/alert';
import { settle } from '@/lib/api';
import { getHouse } from '@/lib/queries';

export const metadata: Metadata = { title: 'Edit house' };

async function EditHouse({ id }: { id: string }) {
  const house = await settle(getHouse(id));

  if (!house.ok) {
    return <ErrorAlert>{house.error.message}</ErrorAlert>;
  }

  return <HouseForm house={house.data} />;
}

export default async function EditHousePage({
  params,
}: PageProps<'/my-houses/[id]/edit'>) {
  const { id } = await params;

  return (
    <RequireOwner path={`/my-houses/${id}/edit`}>
      <Suspense fallback={<LoadingState />}>
        <EditHouse id={id} />
      </Suspense>
    </RequireOwner>
  );
}
