'use client';

import Link from 'next/link';
import { useState } from 'react';
import { toast } from 'sonner';

import { createBooking, previewStayCost } from '@/actions/bookings';
import { AvailabilityCalendar } from '@/components/booking/availability-calendar';
import { ErrorAlert } from '@/components/ui/alert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import type { CalendarStatus, CostPreview, HouseDetail } from '@/lib/types';
import type { Booking } from '@/lib/types';

// The guest booking flow on the house page: the availability calendar for picking the stay
// period, the automatically calculated total for the selection, and the submit that creates
// the booking request. Successes and failures (for example a period taken in the meantime)
// are shown without leaving the flow in a broken state.

interface BookingPanelProps {
  house: HouseDetail;
  /** Status of every date of the bookable window, keyed by ISO date (YYYY-MM-DD). */
  days: Record<string, CalendarStatus>;
  /** First date of the bookable window (ISO). */
  from: string;
  /** Last date of the bookable window (ISO). */
  to: string;
}

function formatDay(value: string): string {
  const [year, month, day] = value.split('-').map(Number);
  return new Date(year!, month! - 1, day!).toLocaleDateString(undefined, {
    month: 'short',
    day: 'numeric',
  });
}

function formatNight(value: string): string {
  const [year, month, day] = value.split('-').map(Number);
  return new Date(year!, month! - 1, day!).toLocaleDateString(undefined, {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
  });
}

export function BookingPanel({ house, days, from, to }: BookingPanelProps) {
  const [checkIn, setCheckIn] = useState<string | null>(null);
  const [checkOut, setCheckOut] = useState<string | null>(null);
  const [guests, setGuests] = useState(1);
  const [guestsError, setGuestsError] = useState<string | null>(null);
  const [preview, setPreview] = useState<CostPreview | null>(null);
  const [previewError, setPreviewError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [created, setCreated] = useState<Booking | null>(null);

  async function handleRangeSelected(newCheckIn: string, newCheckOut: string) {
    setCheckIn(newCheckIn);
    setCheckOut(newCheckOut);
    setPreview(null);
    setPreviewError(null);
    setSubmitError(null);
    setCreated(null);

    // The total for the selection is calculated by the backend, so it always matches the
    // prices of the house (special dates included).
    const result = await previewStayCost(house.id, newCheckIn, newCheckOut);
    if (result.ok) {
      setPreview(result.data);
    } else {
      setPreviewError(result.message);
    }
  }

  async function handleSubmit() {
    if (!checkIn || !checkOut) {
      return;
    }

    // The selector limits the choice to the current capacity, but the owner may have
    // lowered it since the page was loaded — the server has the final say.
    if (guests > house.capacity) {
      setGuestsError(`This house accommodates at most ${house.capacity} guests.`);
      return;
    }
    setGuestsError(null);
    setSubmitting(true);
    setSubmitError(null);

    // The promo code input arrives with the promo code tasks; the payload already carries
    // the field, so the backend can store the applied code.
    const result = await createBooking(house.id, checkIn, checkOut, guests, null);
    setSubmitting(false);

    if (result.ok) {
      setCreated(result.data);
      toast.success('Booking request created.');
    } else {
      const capacityMessage = result.errors.guests?.[0];
      if (capacityMessage) {
        setGuestsError(capacityMessage);
      }
      setSubmitError(result.message);
      toast.error(result.message);
    }
  }

  if (created) {
    return (
      <div className="flex flex-col gap-3">
        <p className="font-semibold">Your booking request has been created.</p>
        <p className="text-muted-foreground">
          {formatDay(created.checkIn)} – {formatDay(created.checkOut)} · {created.guests}{' '}
          {created.guests === 1 ? 'guest' : 'guests'} · {created.totalPrice.toFixed(2)}{' '}
          {created.currency}
        </p>
        <p className="flex flex-wrap items-center gap-2 text-muted-foreground">
          Current status:
          <Badge variant="cover">{created.status}</Badge>
          The owner reviews the request and confirms it.
        </p>
        <div className="flex flex-wrap items-center gap-2.5">
          <Button asChild variant="secondary" size="sm">
            <Link href="/bookings">My bookings</Link>
          </Button>
          <Button asChild variant="secondary" size="sm">
            <Link href={`/houses/${house.id}`}>Back to the house</Link>
          </Button>
        </div>
      </div>
    );
  }

  return (
    <div className="flex flex-wrap gap-5">
      <AvailabilityCalendar
        days={days}
        from={from}
        to={to}
        onSelectRange={handleRangeSelected}
      />

      <div className="flex min-w-[280px] flex-1 flex-col gap-3">
        <div className="flex min-h-10 items-center font-semibold">
          {checkIn && checkOut ? (
            <>
              {formatDay(checkIn)} – {formatDay(checkOut)}
            </>
          ) : (
            <span className="text-muted-foreground">
              Pick your dates on the calendar.
            </span>
          )}
        </div>

        <ErrorAlert>{previewError ?? submitError}</ErrorAlert>

        <div className="flex flex-col gap-1.5">
          <span className="text-sm font-semibold">Guests</span>
          <Select
            value={String(guests)}
            onValueChange={(value) => {
              setGuests(Number(value));
              setGuestsError(null);
            }}
          >
            <SelectTrigger className="max-w-[200px]" aria-invalid={Boolean(guestsError)}>
              <SelectValue />
            </SelectTrigger>
            <SelectContent>
              {Array.from({ length: house.capacity }, (_, index) => index + 1).map(
                (count) => (
                  <SelectItem key={count} value={String(count)}>
                    {count} {count === 1 ? 'guest' : 'guests'}
                  </SelectItem>
                ),
              )}
            </SelectContent>
          </Select>
          {guestsError ? (
            <p className="text-sm text-destructive">{guestsError}</p>
          ) : (
            <p className="text-xs text-muted-foreground">
              This house accommodates up to {house.capacity} guests.
            </p>
          )}
        </div>

        {preview && (
          <div className="flex flex-col gap-1.5 rounded-lg border bg-muted/30 p-4">
            <div className="flex items-center justify-between text-sm font-semibold">
              <span>
                {formatDay(preview.checkIn)} – {formatDay(preview.checkOut)} ·{' '}
                {preview.nightsCount} {preview.nightsCount === 1 ? 'night' : 'nights'}
              </span>
              <span className="text-muted-foreground">
                {house.basePrice.toFixed(2)} {house.currency} base rate
              </span>
            </div>

            {/* The per-night breakdown recalculates whenever the dates change: every
                night of the stay with its effective price, special rates marked. */}
            <ul className="max-h-56 overflow-y-auto text-sm">
              {preview.nights.map((night) => (
                <li
                  key={night.date}
                  className="flex items-center justify-between border-b border-dashed py-1 last:border-none"
                >
                  <span className="text-muted-foreground">{formatNight(night.date)}</span>
                  <span className="flex items-center gap-2">
                    <span>{night.price.toFixed(2)} {house.currency}</span>
                    {night.isSpecial && (
                      <span className="rounded-full bg-warning-soft px-2 py-0.5 text-[10px] font-bold tracking-wide text-warning uppercase">
                        special
                      </span>
                    )}
                  </span>
                </li>
              ))}
            </ul>

            <div className="flex items-center justify-between border-t pt-2 font-semibold">
              <span>Total</span>
              <span>
                {preview.total.toFixed(2)} {preview.currency}
              </span>
            </div>
          </div>
        )}

        <Button
          type="button"
          onClick={handleSubmit}
          disabled={!checkIn || !checkOut || submitting || Boolean(previewError)}
        >
          {submitting ? 'Creating…' : 'Request booking'}
        </Button>
        <p className="text-xs text-muted-foreground">
          The request starts as pending; nothing is charged. The owner confirms or cancels
          it, and you can cancel it yourself any time before that.
        </p>
      </div>
    </div>
  );
}
