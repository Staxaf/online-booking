import { CatalogPager } from '@/components/houses/catalog-pager';
import { HouseCard } from '@/components/houses/house-card';
import { HouseSearchFiltersForm } from '@/components/houses/house-search-filters';
import { EmptyState } from '@/components/shared/empty-state';
import { Page } from '@/components/shared/page';
import { PageHeader } from '@/components/shared/page-header';
import { ErrorAlert } from '@/components/ui/alert';
import { settle } from '@/lib/api';
import {
  getFavoriteHouseIds,
  hasHouseFilters,
  searchHouses,
  type HouseSearchFilters,
} from '@/lib/queries';
import { getCurrentUser } from '@/lib/session';

// Public house catalog: the home page of the application. Guests narrow the catalog with
// the search field and the guests, dates and price filters instead of browsing every
// house; results come from the house search API, ten per page.

type SearchParams = Record<string, string | string[] | undefined>;

function readParam(params: SearchParams, key: string): string | undefined {
  const value = params[key];
  const text = typeof value === 'string' ? value.trim() : '';
  return text.length > 0 ? text : undefined;
}

function readPositiveInt(params: SearchParams, key: string): number | undefined {
  const text = readParam(params, key);
  if (text === undefined) {
    return undefined;
  }
  const value = Number(text);
  return Number.isInteger(value) && value > 0 ? value : undefined;
}

function readPrice(params: SearchParams, key: string): number | undefined {
  const text = readParam(params, key);
  if (text === undefined) {
    return undefined;
  }
  const value = Number(text);
  return Number.isFinite(value) && value >= 0 ? value : undefined;
}

function readIsoDate(params: SearchParams, key: string): string | undefined {
  const text = readParam(params, key);
  return text !== undefined && /^\d{4}-\d{2}-\d{2}$/.test(text) ? text : undefined;
}

function parsePage(params: SearchParams) {
  const page = readPositiveInt(params, 'page');
  return page ?? 1;
}

/** Reads the filters from the URL, dropping values that are not usable. */
function parseFilters(params: SearchParams): HouseSearchFilters {
  return {
    q: readParam(params, 'q'),
    guests: readPositiveInt(params, 'guests'),
    checkIn: readIsoDate(params, 'checkIn'),
    checkOut: readIsoDate(params, 'checkOut'),
    minPrice: readPrice(params, 'minPrice'),
    maxPrice: readPrice(params, 'maxPrice'),
  };
}

/** Serializes the filters back into a query string (without the page parameter). */
function serializeFilters(filters: HouseSearchFilters): string {
  const params = new URLSearchParams();
  if (filters.q) {
    params.set('q', filters.q);
  }
  if (filters.guests) {
    params.set('guests', String(filters.guests));
  }
  if (filters.checkIn) {
    params.set('checkIn', filters.checkIn);
  }
  if (filters.checkOut) {
    params.set('checkOut', filters.checkOut);
  }
  if (filters.minPrice !== undefined) {
    params.set('minPrice', String(filters.minPrice));
  }
  if (filters.maxPrice !== undefined) {
    params.set('maxPrice', String(filters.maxPrice));
  }
  return params.toString();
}

export default async function CatalogPage({ searchParams }: PageProps<'/'>) {
  const params = await searchParams;
  const page = parsePage(params);
  const filters = parseFilters(params);
  const filtering = hasHouseFilters(filters);

  const result = await settle(searchHouses(filters, page));
  const user = await getCurrentUser();
  const favoriteIds = user ? await getFavoriteHouseIds() : [];

  if (!result.ok) {
    return (
      <Page>
        <PageHeader title="Houses" subtitle="Browse the catalog and find a house for your stay." />
        <ErrorAlert>{result.error.message}</ErrorAlert>
      </Page>
    );
  }

  const { items, totalItems, totalPages } = result.data;

  return (
    <Page>
      <PageHeader
        title="Houses"
        subtitle="Browse the catalog and open a house to see details and prices for your dates."
      />

      <HouseSearchFiltersForm filters={filters} />

      <p className="text-sm text-muted-foreground" role="status">
        {filtering
          ? `${totalItems} ${totalItems === 1 ? 'house matches' : 'houses match'} your filters.`
          : `${totalItems} ${totalItems === 1 ? 'house' : 'houses'} in the catalog.`}
      </p>

      {items.length === 0 ? (
        <EmptyState>
          {filtering
            ? 'No houses match your filters. Try clearing them or widening the dates and price range.'
            : 'No houses have been listed yet. Owners can add the first one.'}
        </EmptyState>
      ) : (
        <div className="grid grid-cols-[repeat(auto-fill,minmax(260px,1fr))] gap-5">
          {items.map((house, index) => (
            <HouseCard
              key={house.id}
              house={house}
              eager={index < 3}
              favorited={favoriteIds.includes(house.id)}
              showFavoriteToggle={Boolean(user)}
            />
          ))}
        </div>
      )}

      {(totalPages > 1 || page > 1) && (
        <CatalogPager
          page={page}
          totalPages={totalPages}
          filterParams={serializeFilters(filters)}
        />
      )}
    </Page>
  );
}
