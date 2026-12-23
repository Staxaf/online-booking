import { Suspense } from 'react';
import type { Metadata } from 'next';
import Link from 'next/link';

import { RequireOwner } from '@/components/auth/require-owner';
import { BookingStatusBadge } from '@/components/booking/booking-status-badge';
import { OwnerBookingActions } from '@/components/booking/owner-booking-actions';
import { OwnerBookingsHouseFilter } from '@/components/booking/owner-bookings-house-filter';
import { EmptyState } from '@/components/shared/empty-state';
import { LocalDate } from '@/components/shared/local-date';
import { LoadingState } from '@/components/shared/loading-state';
import { Page } from '@/components/shared/page';
import { PageHeader } from '@/components/shared/page-header';
import { ErrorAlert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import { settle } from '@/lib/api';
import { getMyHouses, getOwnerBookings } from '@/lib/queries';

// The owner booking inbox: every booking request for the owner's houses, with status and
// house filters. Confirming a pending request blocks its dates; cancelling releases them.

export const metadata: Metadata = { title: 'Booking requests' };

const STATUS_FILTERS: { label: string; value: string }[] = [
  { label: 'All', value: '' },
  { label: 'Pending', value: 'Pending' },
  { label: 'Confirmed', value: 'Confirmed' },
  { label: 'Cancelled', value: 'Cancelled' },
];

function parsePage(value: string | string[] | undefined) {
  return typeof value === 'string' && /^[1-9]\d{0,5}$/.test(value) ? Number(value) : 1;
}

function parseFilter(value: string | string[] | undefined) {
  return typeof value === 'string' && value ? value : undefined;
}

function nights(booking: { checkIn: string; checkOut: string }) {
  const [inYear, inMonth, inDay] = booking.checkIn.split('-').map(Number);
  const [outYear, outMonth, outDay] = booking.checkOut.split('-').map(Number);
  const checkIn = Date.UTC(inYear!, inMonth! - 1, inDay!);
  const checkOut = Date.UTC(outYear!, outMonth! - 1, outDay!);
  return Math.round((checkOut - checkIn) / 86_400_000);
}

/** Builds the inbox URL for the given filters and page. */
function inboxHref(status: string, houseId: number | null, page?: number) {
  const params = new URLSearchParams();
  if (status) {
    params.set('status', status);
  }
  if (houseId !== null) {
    params.set('houseId', String(houseId));
  }
  if (page && page > 1) {
    params.set('page', String(page));
  }
  const query = params.toString();
  return query ? `/bookings/owner?${query}` : '/bookings/owner';
}

async function OwnerBookings({
  searchParams,
}: {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
}) {
  const params = await searchParams;
  const page = parsePage(params.page);
  const status = parseFilter(params.status) ?? '';
  const houseIdParam = parseFilter(params.houseId);
  const houseId =
    houseIdParam && /^\d+$/.test(houseIdParam) ? Number(houseIdParam) : null;

  const [bookings, houses] = await Promise.all([
    settle(getOwnerBookings(page, status || undefined, houseId ?? undefined)),
    settle(getMyHouses()),
  ]);

  if (!bookings.ok) {
    return <ErrorAlert>{bookings.error.message}</ErrorAlert>;
  }
  if (!houses.ok) {
    return <ErrorAlert>{houses.error.message}</ErrorAlert>;
  }

  const { items, totalPages } = bookings.data;

  return (
    <Page>
      <PageHeader
        title="Booking requests"
        subtitle="Requests for your houses: confirm to block the dates, cancel to release them."
      />

      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="flex flex-wrap items-center gap-1.5">
          {STATUS_FILTERS.map((filter) => {
            const active = status === filter.value;
            return (
              <Button
                key={filter.label}
                asChild
                variant={active ? 'default' : 'secondary'}
                size="sm"
              >
                <Link href={inboxHref(filter.value, houseId)} scroll={false}>
                  {filter.label}
                </Link>
              </Button>
            );
          })}
        </div>

        {houses.data.length > 0 && (
          <OwnerBookingsHouseFilter houses={houses.data} houseId={houseId} />
        )}
      </div>

      {items.length === 0 ? (
        <EmptyState>
          {totalPages > 0
            ? 'There are no bookings on this page.'
            : 'No booking requests yet. They appear here as soon as guests book your houses.'}
        </EmptyState>
      ) : (
        <Card className="p-2 sm:p-4">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>House</TableHead>
                <TableHead>Guest</TableHead>
                <TableHead>Stay</TableHead>
                <TableHead>Guests</TableHead>
                <TableHead>Total</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>Actions</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {items.map((booking) => (
                <TableRow key={booking.id}>
                  <TableCell>
                    <Link
                      href={`/houses/${booking.house.id}`}
                      className="font-semibold hover:underline"
                    >
                      {booking.house.name}
                    </Link>
                  </TableCell>
                  <TableCell>{booking.guest.name}</TableCell>
                  <TableCell>
                    <LocalDate value={booking.checkIn} /> –{' '}
                    <LocalDate value={booking.checkOut} />
                    <span className="text-muted-foreground">
                      {' '}
                      ({nights(booking)} {nights(booking) === 1 ? 'night' : 'nights'})
                    </span>
                  </TableCell>
                  <TableCell>{booking.guests}</TableCell>
                  <TableCell>
                    <div className="flex flex-col">
                      <span className="font-semibold">
                        {booking.totalPrice.toFixed(2)} {booking.currency}
                      </span>
                      {booking.discountAmount > 0 && (
                        <span className="text-xs text-muted-foreground">
                          {booking.baseTotalPrice.toFixed(2)} −{' '}
                          {booking.discountAmount.toFixed(2)} discount
                          {booking.promoCode ? ` (${booking.promoCode})` : ''}
                        </span>
                      )}
                    </div>
                  </TableCell>
                  <TableCell>
                    <BookingStatusBadge status={booking.status} />
                  </TableCell>
                  <TableCell>
                    <OwnerBookingActions bookingId={booking.id} status={booking.status} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </Card>
      )}

      {(totalPages > 1 || page > 1) && (
        <nav
          aria-label="Booking request pages"
          className="flex flex-wrap items-center justify-center gap-2.5"
        >
          <Button asChild variant="secondary" disabled={page <= 1}>
            {page > 1 ? (
              <Link href={inboxHref(status, houseId, page - 1)} scroll={false}>
                ← Previous
              </Link>
            ) : (
              '← Previous'
            )}
          </Button>
          <span className="text-muted-foreground">
            Page {page} of {totalPages}
          </span>
          <Button asChild variant="secondary" disabled={page >= totalPages}>
            {page < totalPages ? (
              <Link href={inboxHref(status, houseId, page + 1)} scroll={false}>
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

export default function OwnerBookingsPage({
  searchParams,
}: PageProps<'/bookings/owner'>) {
  return (
    <RequireOwner path="/bookings/owner">
      <Suspense fallback={<LoadingState />}>
        <OwnerBookings searchParams={searchParams} />
      </Suspense>
    </RequireOwner>
  );
}
