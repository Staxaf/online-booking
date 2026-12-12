import { Suspense } from 'react';
import type { Metadata } from 'next';
import Link from 'next/link';

import { RequireOwner } from '@/components/auth/require-owner';
import { PhotosManager } from '@/components/photos/photos-manager';
import { LoadingState } from '@/components/shared/loading-state';
import { Page } from '@/components/shared/page';
import { PageHeader } from '@/components/shared/page-header';
import { ErrorAlert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { settle } from '@/lib/api';
import { getHouse, getHouseImages } from '@/lib/queries';

export const metadata: Metadata = { title: 'Photos' };

async function HousePhotos({ id }: { id: string }) {
  const [house, images] = await Promise.all([
    settle(getHouse(id)),
    settle(getHouseImages(id)),
  ]);

  if (!house.ok) {
    return <ErrorAlert>{house.error.message}</ErrorAlert>;
  }
  if (!images.ok) {
    return <ErrorAlert>{images.error.message}</ErrorAlert>;
  }

  return (
    <Page>
      <PageHeader
        title={`Photos — ${house.data.name}`}
        subtitle="Upload JPG, PNG or WebP images up to 5 MB. The first photo becomes the cover; promote another one any time."
      >
        <Button asChild variant="secondary">
          <Link href="/my-houses">← My houses</Link>
        </Button>
      </PageHeader>
      <PhotosManager houseId={house.data.id} images={images.data} />
    </Page>
  );
}

export default async function PhotosPage({
  params,
}: PageProps<'/my-houses/[id]/photos'>) {
  const { id } = await params;

  return (
    <RequireOwner path={`/my-houses/${id}/photos`}>
      <Suspense fallback={<LoadingState>Loading photos…</LoadingState>}>
        <HousePhotos id={id} />
      </Suspense>
    </RequireOwner>
  );
}
