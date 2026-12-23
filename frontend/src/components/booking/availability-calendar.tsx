'use client';

import { useMemo, useState } from 'react';

import { Button } from '@/components/ui/button';
import type { CalendarStatus } from '@/lib/types';

// The per-house availability calendar. The server sends the status of every date of the
// bookable window; the guest picks a check-in and a check-out day on it. Occupied and
// blocked dates cannot be chosen, and a period that overlaps them is rejected with a clear
// message. `onSelectRange` is the integration point used by the booking flow.

interface AvailabilityCalendarProps {
  /** Status of every date of the window, keyed by ISO date (YYYY-MM-DD). */
  days: Record<string, CalendarStatus>;
  /** First date of the bookable window (ISO); nothing earlier can be selected. */
  from: string;
  /** Last date of the bookable window (ISO). */
  to: string;
  /** Called whenever the guest completes a valid check-in/check-out selection. */
  onSelectRange?: (checkIn: string, checkOut: string) => void;
}

const WEEKDAYS = ['Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa', 'Su'];

function parseIso(value: string): Date {
  const [year, month, day] = value.split('-').map(Number);
  return new Date(year!, month! - 1, day!);
}

function toIso(date: Date): string {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
}

function nightsCount(checkIn: string, checkOut: string): number {
  return Math.round(
    (parseIso(checkOut).getTime() - parseIso(checkIn).getTime()) / 86_400_000,
  );
}

function formatDay(value: string): string {
  return parseIso(value).toLocaleDateString(undefined, {
    month: 'short',
    day: 'numeric',
  });
}

export function AvailabilityCalendar({
  days,
  from,
  to,
  onSelectRange,
}: AvailabilityCalendarProps) {
  // The initially shown month: the first month of the window that has a selectable date.
  const initialMonth = useMemo(() => {
    const first = parseIso(from);
    return new Date(first.getFullYear(), first.getMonth(), 1);
  }, [from]);

  const [month, setMonth] = useState(initialMonth);
  const [checkIn, setCheckIn] = useState<string | null>(null);
  const [checkOut, setCheckOut] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  const canGoBack = toIso(month) > from;
  const canGoForward = toIso(new Date(month.getFullYear(), month.getMonth() + 1, 0)) < to;

  function goBack() {
    setMessage(null);
    setMonth(new Date(month.getFullYear(), month.getMonth() - 1, 1));
  }

  function goForward() {
    setMessage(null);
    setMonth(new Date(month.getFullYear(), month.getMonth() + 1, 1));
  }

  function handleDayClick(day: string) {
    setMessage(null);

    // A completed selection restarts with a new check-in.
    if (!checkIn || checkOut) {
      setCheckIn(day);
      setCheckOut(null);
      return;
    }

    // Clicking the check-in day (or an earlier one) starts over.
    if (day <= checkIn) {
      setCheckIn(day);
      setCheckOut(null);
      return;
    }

    // The stay covers the nights from check-in up to check-out: every one of them must be
    // free, otherwise the selection is rejected.
    const nights: string[] = [];
    for (
      let night = parseIso(checkIn);
      night < parseIso(day);
      night.setDate(night.getDate() + 1)
    ) {
      nights.push(toIso(night));
    }

    if (nights.some((night) => days[night] !== 'available')) {
      setMessage(
        'The selected period includes occupied dates. Please pick different dates.',
      );
      return;
    }

    setCheckOut(day);
    onSelectRange?.(checkIn, day);
  }

  // The cells of the month grid: blanks for the offset to Monday, then one cell per day.
  const cells = useMemo(() => {
    const year = month.getFullYear();
    const monthIndex = month.getMonth();
    const firstWeekday = (new Date(year, monthIndex, 1).getDay() + 6) % 7;
    const daysInMonth = new Date(year, monthIndex + 1, 0).getDate();

    const blanks = Array.from({ length: firstWeekday }, () => null);
    const dates = Array.from({ length: daysInMonth }, (_, index) =>
      toIso(new Date(year, monthIndex, index + 1)),
    );
    return [...blanks, ...dates];
  }, [month]);

  const monthTitle = month.toLocaleDateString(undefined, {
    month: 'long',
    year: 'numeric',
  });

  return (
    <div className="flex max-w-[420px] flex-col gap-3">
      <div className="flex items-center justify-between gap-2">
        <Button
          type="button"
          variant="secondary"
          size="sm"
          onClick={goBack}
          disabled={!canGoBack}
        >
          ←
        </Button>
        <span className="font-semibold capitalize">{monthTitle}</span>
        <Button
          type="button"
          variant="secondary"
          size="sm"
          onClick={goForward}
          disabled={!canGoForward}
        >
          →
        </Button>
      </div>

      <div className="grid grid-cols-7 gap-1 text-center">
        {WEEKDAYS.map((weekday) => (
          <span
            key={weekday}
            className="py-1 text-xs font-bold text-muted-foreground uppercase"
          >
            {weekday}
          </span>
        ))}

        {cells.map((day, index) => {
          if (day === null) {
            return <span key={`blank-${index}`} />;
          }

          const status = days[day];
          const isPast = day < from;
          const isOutsideWindow = day > to || status === undefined;
          const disabled = isPast || isOutsideWindow || status !== 'available';

          const isEndpoint = day === checkIn || day === checkOut;
          const isInRange = Boolean(
            checkIn &&
            checkOut &&
            day > checkIn &&
            day < checkOut &&
            status === 'available',
          );

          return (
            <button
              key={day}
              type="button"
              disabled={disabled}
              aria-label={`${day}: ${status ?? 'not bookable'}`}
              onClick={() => handleDayClick(day)}
              className={
                isEndpoint
                  ? 'size-10 rounded-md bg-primary text-sm font-bold text-primary-foreground'
                  : isInRange
                    ? 'size-10 rounded-md bg-primary-soft text-sm font-semibold text-primary-dark'
                    : isPast || isOutsideWindow
                      ? 'size-10 rounded-md text-sm text-muted-foreground/40'
                      : status === 'blocked'
                        ? 'size-10 rounded-md bg-destructive-soft text-sm text-destructive line-through'
                        : status === 'occupied'
                          ? 'text-warning-dark size-10 rounded-md bg-warning-soft text-sm line-through'
                          : 'size-10 rounded-md text-sm hover:bg-muted'
              }
            >
              {Number(day.slice(8))}
            </button>
          );
        })}
      </div>

      <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground">
        <span className="flex items-center gap-1.5">
          <span className="size-3 rounded-sm bg-primary-soft" /> selected
        </span>
        <span className="flex items-center gap-1.5">
          <span className="size-3 rounded-sm border" /> available
        </span>
        <span className="flex items-center gap-1.5">
          <span className="size-3 rounded-sm bg-warning-soft" /> occupied (pending)
        </span>
        <span className="flex items-center gap-1.5">
          <span className="size-3 rounded-sm bg-destructive-soft" /> blocked (confirmed)
        </span>
      </div>

      <div aria-live="polite" className="min-h-5 text-sm">
        {message && <p className="text-destructive">{message}</p>}
        {!message && checkIn && checkOut && (
          <p className="text-muted-foreground">
            {formatDay(checkIn)} – {formatDay(checkOut)} ·{' '}
            {nightsCount(checkIn, checkOut)} night
            {nightsCount(checkIn, checkOut) === 1 ? '' : 's'}
          </p>
        )}
        {!message && checkIn && !checkOut && (
          <p className="text-muted-foreground">Now pick a check-out day.</p>
        )}
      </div>
    </div>
  );
}
