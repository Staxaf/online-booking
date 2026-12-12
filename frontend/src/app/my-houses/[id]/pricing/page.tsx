import { Suspense } from 'react';
import type { Metadata } from 'next';
import Link from 'next/link';

import { RequireOwner } from '@/components/auth/require-owner';
import { PricingManager } from '@/components/pricing/pricing-manager';
import { LoadingState } from '@/components/shared/loading-state';
import { Page } from '@/components/shared/page';
import { PageHeader } from '@/components/shared/page-header';
import { ErrorAlert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { settle } from '@/lib/api';
import { getHouse, getSpecialPrices } from '@/lib/queries';

export const metadata: Metadata = { title: 'Pricing' };

async function HousePricing({ id }: { id: string }) {
  const [house, prices] = await Promise.all([
    settle(getHouse(id)),
    settle(getSpecialPrices(id)),
  ]);

  if (!house.ok) {
    return <ErrorAlert>{house.error.message}</ErrorAlert>;
  }
  if (!prices.ok) {
    return <ErrorAlert>{prices.error.message}</ErrorAlert>;
  }

  return (
    <Page>
      <PageHeader
        title={`Pricing — ${house.data.name}`}
        subtitle="Base rate and special-date rates that override it for selected periods."
      >
        <Button asChild variant="secondary">
          <Link href="/my-houses">← My houses</Link>
        </Button>
      </PageHeader>
      <PricingManager house={house.data} prices={prices.data} />
    </Page>
  );
}

export default async function PricingPage({
  params,
}: PageProps<'/my-houses/[id]/pricing'>) {
  const { id } = await params;

  return (
    <RequireOwner path={`/my-houses/${id}/pricing`}>
      <Suspense fallback={<LoadingState>Loading pricing…</LoadingState>}>
        <HousePricing id={id} />
      </Suspense>
    </RequireOwner>
  );
}
