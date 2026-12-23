import { Suspense } from 'react';
import type { Metadata } from 'next';
import Link from 'next/link';
import { redirect } from 'next/navigation';

import { BookingStatusBadge } from '@/components/booking/booking-status-badge';
import { CancelBookingButton } from '@/components/booking/cancel-booking-button';
import { EmptyState } from '@/components/shared/empty-state';
import { HouseImage } from '@/components/shared/house-image';
import { LocalDate } from '@/components/shared/local-date';
import { LoadingState } from '@/components/shared/loading-state';
import { Page } from '@/components/shared/page';
import { PageHeader } from '@/components/shared/page-header';
import { ErrorAlert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { settle } from '@/lib/api';
import { getMyBookings } from '@/lib/queries';
import { getCurrentUser } from '@/lib/session';
import type { Booking } from '@/lib/types';

// My bookings: the guest's own booking requests with their current status. Owners confirm
// or cancel them, and the guest can cancel their own bookings on this page.

export const metadata: Metadata = { title: 'My bookings' };

function parsePage(value: string | string[] | undefined) {
  return typeof value === 'string' && /^[1-9]\d{0,5}$/.test(value) ? Number(value) : 1;
}

function nights(booking: Booking) {
  const [inYear, inMonth, inDay] = booking.checkIn.split('-').map(Number);
  const [outYear, outMonth, outDay] = booking.checkOut.split('-').map(Number);
  const checkIn = Date.UTC(inYear!, inMonth! - 1, inDay!);
  const checkOut = Date.UTC(outYear!, outMonth! - 1, outDay!);
  return Math.round((checkOut - checkIn) / 86_400_000);
}

function BookingCard({ booking }: { booking: Booking }) {
  return (
    <Card className="flex flex-wrap items-center gap-4">
      <HouseImage
        src={booking.house.primaryImageUrl}
        alt={booking.house.name}
        sizes="96px"
        className="size-20 rounded-lg text-2xl"
      />

      <div className="min-w-[220px] flex-1">
        <Link
          href={`/houses/${booking.house.id}`}
          className="font-semibold hover:underline"
        >
          {booking.house.name}
        </Link>
        <p className="text-muted-foreground">{booking.house.location}</p>
        <p className="mt-1">
          <LocalDate value={booking.checkIn} /> – <LocalDate value={booking.checkOut} /> ·{' '}
          {nights(booking)} {nights(booking) === 1 ? 'night' : 'nights'} ·{' '}
          {booking.guests} {booking.guests === 1 ? 'guest' : 'guests'}
        </p>
        {booking.promoCode && (
          <p className="mt-0.5 text-xs text-muted-foreground">
            Promo code {booking.promoCode}
            {booking.discountAmount > 0
              ? ` · discount ${booking.discountAmount.toFixed(2)} ${booking.currency}`
              : ''}
          </p>
        )}
      </div>

      <div className="flex flex-col items-start gap-1.5 sm:items-end">
        <BookingStatusBadge status={booking.status} />
        <span className="font-semibold">
          {booking.totalPrice.toFixed(2)} {booking.currency}
        </span>
        <span className="text-xs text-muted-foreground">
          Requested <LocalDate value={booking.createdAt} />
        </span>
        {booking.status !== 'Cancelled' && <CancelBookingButton bookingId={booking.id} />}
      </div>
    </Card>
  );
}

async function MyBookings({
  searchParams,
}: {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
}) {
  const [user, page] = await Promise.all([getCurrentUser(), searchParams]);
  const pageNumber = parsePage(page.page);

  if (!user) {
    redirect('/login?next=%2Fbookings');
  }

  const result = await settle(getMyBookings(pageNumber));
  if (!result.ok) {
    return <ErrorAlert>{result.error.message}</ErrorAlert>;
  }

  const { items, totalPages } = result.data;

  return (
    <Page>
      <PageHeader
        title="My bookings"
        subtitle="Your booking requests with their current status."
      />

      {items.length === 0 ? (
        <EmptyState>
          {totalPages > 0
            ? 'There are no bookings on this page.'
            : 'You have no bookings yet. Browse the houses and book your stay.'}
          <Button asChild variant="secondary" size="sm">
            <Link href="/">Browse houses</Link>
          </Button>
        </EmptyState>
      ) : (
        <div className="flex flex-col gap-4">
          {items.map((booking) => (
            <BookingCard key={booking.id} booking={booking} />
          ))}
        </div>
      )}

      {(totalPages > 1 || pageNumber > 1) && (
        <nav
          aria-label="Booking pages"
          className="flex flex-wrap items-center justify-center gap-2.5"
        >
          <Button asChild variant="secondary" disabled={pageNumber <= 1}>
            {pageNumber > 1 ? (
              <Link href={`/bookings?page=${pageNumber - 1}`} scroll={false}>
                ← Previous
              </Link>
            ) : (
              '← Previous'
            )}
          </Button>
          <span className="text-muted-foreground">
            Page {pageNumber} of {totalPages}
          </span>
          <Button asChild variant="secondary" disabled={pageNumber >= totalPages}>
            {pageNumber < totalPages ? (
              <Link href={`/bookings?page=${pageNumber + 1}`} scroll={false}>
                Next →
              </Link>
            ) : (
              'Next →'
            )}
          </Button>
        </nav>
      )}
    </Page>
  );
}

export default function BookingsPage({ searchParams }: PageProps<'/bookings'>) {
  return (
    <Suspense fallback={<LoadingState />}>
      <MyBookings searchParams={searchParams} />
    </Suspense>
  );
}
