import type { ReactNode } from 'react';
import Link from 'next/link';

import { Button } from '@/components/ui/button';

interface PagerLinkProps {
  page: number;
  enabled: boolean;
  children: ReactNode;
}

function PagerLink({ page, enabled, children }: PagerLinkProps) {
  if (!enabled) {
    return (
      <Button variant="secondary" disabled>
        {children}
      </Button>
    );
  }
  return (
    <Button asChild variant="secondary">
      <Link href={page === 1 ? '/' : `/?page=${page}`} scroll={false}>
        {children}
      </Link>
    </Button>
  );
}

export function CatalogPager({ page, totalPages }: { page: number; totalPages: number }) {
  return (
    <nav
      aria-label="Catalog pages"
      className="flex flex-wrap items-center justify-center gap-2.5"
    >
      <PagerLink page={page - 1} enabled={page > 1}>
        ← Previous
      </PagerLink>
      <span className="text-muted-foreground">
        Page {page} of {totalPages}
      </span>
      <PagerLink page={page + 1} enabled={page < totalPages}>
        Next →
      </PagerLink>
    </nav>
  );
}
