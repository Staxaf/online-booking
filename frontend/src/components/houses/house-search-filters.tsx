import Link from 'next/link';

import { Button } from '@/components/ui/button';
import type { HouseSearchFilters } from '@/lib/queries';

// The search and filter controls of the catalog. A plain GET form submits the filters as
// URL parameters, so results are shareable and no client-side fetching is needed; the
// "Clear" link drops every filter and returns to the full catalog. The fields live in a
// wrapping grid (one column on phones, two on small screens, four from `lg` up) so the
// buttons never overlap the inputs at narrow widths.

interface HouseSearchFiltersFormProps {
  filters: HouseSearchFilters;
}

function InputShell({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <label className="flex min-w-[130px] flex-col gap-1 text-sm font-semibold">
      {label}
      {children}
    </label>
  );
}

const inputClass =
  'h-10 rounded-md border bg-card px-3 text-sm font-normal text-foreground outline-none focus-visible:border-primary';

export function HouseSearchFiltersForm({ filters }: HouseSearchFiltersFormProps) {
  return (
    <form
      method="get"
      action="/"
      className="grid grid-cols-1 gap-3 rounded-xl border bg-card/60 p-4 sm:grid-cols-2 lg:grid-cols-4 lg:items-end"
    >
      <InputShell label="Search">
        <input
          type="search"
          name="q"
          defaultValue={filters.q ?? ''}
          placeholder="Name or description…"
          className={inputClass}
        />
      </InputShell>

      <InputShell label="Guests">
        <input
          type="number"
          name="guests"
          min={1}
          step={1}
          defaultValue={filters.guests ?? ''}
          placeholder="Any"
          className={inputClass}
        />
      </InputShell>

      <InputShell label="Check-in">
        <input
          type="date"
          name="checkIn"
          defaultValue={filters.checkIn ?? ''}
          className={inputClass}
        />
      </InputShell>

      <InputShell label="Check-out">
        <input
          type="date"
          name="checkOut"
          defaultValue={filters.checkOut ?? ''}
          className={inputClass}
        />
      </InputShell>

      <InputShell label="Min price">
        <input
          type="number"
          name="minPrice"
          min={0}
          step="0.01"
          defaultValue={filters.minPrice ?? ''}
          placeholder="—"
          className={inputClass}
        />
      </InputShell>

      <InputShell label="Max price">
        <input
          type="number"
          name="maxPrice"
          min={0}
          step="0.01"
          defaultValue={filters.maxPrice ?? ''}
          placeholder="—"
          className={inputClass}
        />
      </InputShell>

      <div className="flex items-center gap-2 sm:col-span-2 sm:justify-end">
        <Button type="submit">Search</Button>
        <Button asChild variant="secondary">
          <Link href="/">Clear</Link>
        </Button>
      </div>
    </form>
  );
}
