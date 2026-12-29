import { CatalogPager } from '@/components/houses/catalog-pager';
import { HouseCard } from '@/components/houses/house-card';
import { EmptyState } from '@/components/shared/empty-state';
import { Page } from '@/components/shared/page';
import { PageHeader } from '@/components/shared/page-header';
import { ErrorAlert } from '@/components/ui/alert';
import { settle } from '@/lib/api';
import { getFavoriteHouses } from '@/lib/queries';

// The favorites list of the signed-in user: the houses they saved, most recently saved
// first, with the heart to remove them again.

function parsePage(value: string | string[] | undefined) {
  return typeof value === 'string' && /^[1-9]\d{0,5}$/.test(value) ? Number(value) : 1;
}

export default async function FavoritesPage({ searchParams }: PageProps<'/favorites'>) {
  const page = parsePage((await searchParams).page);
  const result = await settle(getFavoriteHouses(page));

  if (!result.ok) {
    return (
      <Page>
        <PageHeader title="Favorites" subtitle="Houses you saved for later." />
        <ErrorAlert>{result.error.message}</ErrorAlert>
      </Page>
    );
  }

  const { items, totalPages } = result.data;

  return (
    <Page>
      <PageHeader
        title="Favorites"
        subtitle="The houses you saved. Tap the heart on a card or on a house page to remove one."
      />

      {items.length === 0 ? (
        <EmptyState>
          {totalPages > 0
            ? 'There are no favorites on this page.'
            : 'You have not saved any houses yet. Browse the catalog and tap the heart on a house you like.'}
        </EmptyState>
      ) : (
        <div className="grid grid-cols-[repeat(auto-fill,minmax(260px,1fr))] gap-5">
          {items.map((house, index) => (
            <HouseCard
              key={house.id}
              house={house}
              eager={index < 3}
              favorited
              showFavoriteToggle
            />
          ))}
        </div>
      )}

      {(totalPages > 1 || page > 1) && (
        <CatalogPager page={page} totalPages={totalPages} basePath="/favorites" />
      )}
    </Page>
  );
}
