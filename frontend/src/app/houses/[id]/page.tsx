import type { Metadata } from 'next';
import Link from 'next/link';
import { notFound } from 'next/navigation';

import { AvailabilityCalendar } from '@/components/booking/availability-calendar';
import { BookingPanel } from '@/components/booking/booking-panel';
import { FavoriteToggle } from '@/components/houses/favorite-toggle';
import { HouseGallery } from '@/components/houses/house-gallery';
import { HouseReviews } from '@/components/houses/house-reviews';
import { HouseImage } from '@/components/shared/house-image';
import { LocalDate } from '@/components/shared/local-date';
import { MessageCard } from '@/components/shared/message-card';
import { Page } from '@/components/shared/page';
import { PageHeader } from '@/components/shared/page-header';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardTitle } from '@/components/ui/card';
import { ErrorAlert } from '@/components/ui/alert';
import { settle } from '@/lib/api';
import {
  getAvailabilityCalendar,
  getFavoriteHouseIds,
  getHouse,
  getHouseImages,
  getHouseRating,
  getHouseReviews,
  getReviewableBookingId,
} from '@/lib/queries';
import { getCurrentUser } from '@/lib/session';
import type { CalendarStatus } from '@/lib/types';

// Public house details: everything a guest needs to know before booking — description,
// location, capacity, the base price, who lists the house, the photo gallery and the
// availability calendar for choosing the stay dates.

export async function generateMetadata({
  params,
}: PageProps<'/houses/[id]'>): Promise<Metadata> {
  const house = await settle(getHouse((await params).id));
  return house.ok
    ? { title: house.data.name, description: house.data.description.slice(0, 160) }
    : {};
}

export default async function HousePage({ params }: PageProps<'/houses/[id]'>) {
  const { id } = await params;

  // The bookable window of the calendar: today until one year ahead.
  const today = new Date();
  const todayIso = today.toISOString().slice(0, 10);
  const windowEnd = new Date(today.getFullYear(), today.getMonth(), today.getDate() + 365)
    .toISOString()
    .slice(0, 10);

  const [houseResult, imagesResult, calendarResult, reviewsResult, ratingResult] =
    await Promise.all([
      settle(getHouse(id)),
      settle(getHouseImages(id)),
      settle(getAvailabilityCalendar(id, todayIso, windowEnd)),
      settle(getHouseReviews(id)),
      settle(getHouseRating(id)),
    ]);
  const user = await getCurrentUser();

  const backLink = (
    <Button asChild variant="secondary">
      <Link href="/">← Back to the catalog</Link>
    </Button>
  );

  const failed = [houseResult, imagesResult].find((result) => !result.ok);
  if (failed?.error.status === 404) {
    notFound();
  }
  if (!houseResult.ok || !imagesResult.ok) {
    return (
      <MessageCard title="House not found" message={failed?.error.message}>
        {backLink}
      </MessageCard>
    );
  }

  const house = houseResult.data;
  const images = imagesResult.data;
  const calendarDays: Record<string, CalendarStatus> = {};
  if (calendarResult.ok) {
    for (const day of calendarResult.data.dates) {
      calendarDays[day.date] = day.status;
    }
  }

  // The review form appears for a signed-in guest with a completed stay of this house
  // that has not been reviewed yet.
  let reviewableBookingId: number | null = null;
  if (user && reviewsResult.ok
    && !reviewsResult.data.items.some((review) => review.author.id === user.id)) {
    reviewableBookingId = await getReviewableBookingId(house.id);
  }

  const favoriteIds = user ? await getFavoriteHouseIds() : [];

  return (
    <Page>
      <HouseImage
        src={house.primaryImageUrl}
        alt={house.name}
        sizes="(min-width: 1100px) 1052px, 100vw"
        className="aspect-2/1 rounded-xl text-5xl"
        eager
      />

      <PageHeader title={house.name} subtitle={house.location}>
        <div className="flex flex-wrap items-center gap-2.5">
          <Badge variant="price">
            {house.basePrice} {house.currency} / night
          </Badge>
          <Badge variant="guest">Up to {house.capacity} guests</Badge>
          {user && (
            <FavoriteToggle
              houseId={house.id}
              initiallyFavorited={favoriteIds.includes(house.id)}
              prominent
            />
          )}
        </div>
      </PageHeader>

      <div className="grid grid-cols-[repeat(auto-fill,minmax(260px,1fr))] gap-5">
        <Card>
          <CardTitle>About this house</CardTitle>
          <p className="py-4 wrap-anywhere whitespace-pre-line">{house.description}</p>
        </Card>

        <Card>
          <CardTitle>Hosted by</CardTitle>
          <dl className="grid grid-cols-[160px_1fr] gap-x-4 gap-y-2">
            <dt className="text-[13.5px] text-muted-foreground">Owner</dt>
            <dd>{house.owner.name}</dd>
            <dt className="text-[13.5px] text-muted-foreground">Listed since</dt>
            <dd>
              <LocalDate value={house.createdAt} />
            </dd>
          </dl>
          <p className="mt-3 text-muted-foreground">
            Owners confirm booking requests and manage pricing.
          </p>
        </Card>
      </div>

      <Card>
        <CardTitle>
          {user && user.id !== house.owner.id ? 'Book this house' : 'Availability'}
        </CardTitle>
        {calendarResult.ok ? (
          user && user.id !== house.owner.id ? (
            <BookingPanel
              house={house}
              days={calendarDays}
              from={todayIso}
              to={windowEnd}
            />
          ) : (
            <>
              <p className="mb-3 text-muted-foreground">
                {user
                  ? 'This is your house, so its calendar is yours to watch; guests book it through this page.'
                  : 'Free and busy dates of the next twelve months. Sign in to book your stay.'}
              </p>
              <AvailabilityCalendar days={calendarDays} from={todayIso} to={windowEnd} />
              {!user && (
                <Button asChild size="sm" className="mt-3 w-fit">
                  <Link href="/login">Sign in to book</Link>
                </Button>
              )}
            </>
          )
        ) : (
          <ErrorAlert>{calendarResult.error.message}</ErrorAlert>
        )}
      </Card>

      {images.length > 0 && (
        <Card>
          <CardTitle>Photos ({images.length})</CardTitle>
          <HouseGallery images={images} />
        </Card>
      )}

      {(reviewsResult.ok && ratingResult.ok) && (
        <HouseReviews
          houseId={house.id}
          reviews={reviewsResult.data.items}
          rating={ratingResult.data}
          reviewableBookingId={reviewableBookingId}
        />
      )}

      {backLink}
    </Page>
  );
}
