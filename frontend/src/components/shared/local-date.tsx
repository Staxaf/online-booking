'use client';

import { useSyncExternalStore } from 'react';

const neverChanges = () => () => {};

/**
 * A date in the visitor's own format. The server does not know that format, so it
 * renders a fixed one that is replaced once the page is interactive.
 */
export function LocalDate({ value }: { value: string }) {
  return useSyncExternalStore(
    neverChanges,
    () => new Date(value).toLocaleDateString(),
    () => value.slice(0, 10),
  );
}
