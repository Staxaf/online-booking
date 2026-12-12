import { CatalogPager } from '@/components/houses/catalog-pager';
import { HouseCard } from '@/components/houses/house-card';
import { EmptyState } from '@/components/shared/empty-state';
import { Page } from '@/components/shared/page';
import { PageHeader } from '@/components/shared/page-header';
import { ErrorAlert } from '@/components/ui/alert';
import { settle } from '@/lib/api';
import { getHouses } from '@/lib/queries';

// Public house catalog: the home page of the application. Every visitor sees the latest
// houses with their cover photo, location, capacity and base price, ten per page.

function parsePage(value: string | string[] | undefined) {
  return typeof value === 'string' && /^[1-9]\d{0,5}$/.test(value) ? Number(value) : 1;
}

export default async function CatalogPage({ searchParams }: PageProps<'/'>) {
  const page = parsePage((await searchParams).page);
  const result = await settle(getHouses(page));

  if (!result.ok) {
    return <ErrorAlert>{result.error.message}</ErrorAlert>;
  }

  const { items, totalPages } = result.data;

  return (
    <Page>
      <PageHeader
        title="Houses"
        subtitle="Browse the catalog and open a house to see details and prices for your dates."
      />

      {items.length === 0 ? (
        <EmptyState>
          {totalPages > 0
            ? 'There are no houses on this page.'
            : 'No houses have been listed yet. Owners can add the first one.'}
        </EmptyState>
      ) : (
        <div className="grid grid-cols-[repeat(auto-fill,minmax(260px,1fr))] gap-5">
          {items.map((house, index) => (
            <HouseCard key={house.id} house={house} eager={index < 3} />
          ))}
        </div>
      )}

      {(totalPages > 1 || page > 1) && (
        <CatalogPager page={page} totalPages={totalPages} />
      )}
    </Page>
  );
}
