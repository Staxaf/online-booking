import type { ReactNode } from 'react';
import Link from 'next/link';

import { Button } from '@/components/ui/button';

interface PagerLinkProps {
  page: number;
  enabled: boolean;
  filterParams: string;
  children: ReactNode;
}

function PagerLink({ page, enabled, filterParams, children }: PagerLinkProps) {
  if (!enabled) {
    return (
      <Button variant="secondary" disabled>
        {children}
      </Button>
    );
  }

  const params = new URLSearchParams(filterParams);
  params.set('page', String(page));
  const query = params.toString();

  return (
    <Button asChild variant="secondary">
      <Link href={query ? `/?${query}` : '/'} scroll={false}>
        {children}
      </Link>
    </Button>
  );
}

interface CatalogPagerProps {
  page: number;
  totalPages: number;
  /** The active filters as a query string (without the page parameter), kept across pages. */
  filterParams?: string;
}

export function CatalogPager({ page, totalPages, filterParams = '' }: CatalogPagerProps) {
  return (
    <nav
      aria-label="Catalog pages"
      className="flex flex-wrap items-center justify-center gap-2.5"
    >
      <PagerLink page={page - 1} enabled={page > 1} filterParams={filterParams}>
        ← Previous
      </PagerLink>
      <span className="text-muted-foreground">
        Page {page} of {totalPages}
      </span>
      <PagerLink page={page + 1} enabled={page < totalPages} filterParams={filterParams}>
        Next →
      </PagerLink>
    </nav>
  );
}
