'use client';

import { useSyncExternalStore } from 'react';

const neverChanges = () => () => {};

function formatDate(value: string) {
  // Date-only values (YYYY-MM-DD) are parsed as local calendar dates, so they keep their
  // day in every timezone instead of shifting when read as UTC midnight.
  const dateOnly = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
  if (dateOnly) {
    return new Date(
      Number(dateOnly[1]),
      Number(dateOnly[2]) - 1,
      Number(dateOnly[3]),
    ).toLocaleDateString();
  }

  return new Date(value).toLocaleDateString();
}

/**
 * A date in the visitor's own format. The server does not know that format, so it
 * renders a fixed one that is replaced once the page is interactive.
 */
export function LocalDate({ value }: { value: string }) {
  return useSyncExternalStore(
    neverChanges,
    () => formatDate(value),
    () => value.slice(0, 10),
  );
}
