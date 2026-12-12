import type { ReactNode } from 'react';

/** Vertical stack of the sections of a page. */
export function Page({ children }: { children: ReactNode }) {
  return <div className="flex flex-col gap-5">{children}</div>;
}
