import type { Metadata } from 'next';
import Link from 'next/link';
import { notFound } from 'next/navigation';

import { AvailabilityCalendar } from '@/components/booking/availability-calendar';
import { HouseGallery } from '@/components/houses/house-gallery';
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
import { getAvailabilityCalendar, getHouse, getHouseImages } from '@/lib/queries';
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

  const [houseResult, imagesResult, calendarResult] = await Promise.all([
    settle(getHouse(id)),
    settle(getHouseImages(id)),
    settle(getAvailabilityCalendar(id, todayIso, windowEnd)),
  ]);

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
            Owners confirm bookings and manage pricing — the booking flow itself arrives
            with the next sprint.
          </p>
        </Card>
      </div>

      <Card>
        <CardTitle>Availability</CardTitle>
        <p className="mb-3 text-muted-foreground">
          Free and busy dates of the next twelve months. Pick a check-in and a check-out
          day to see the period of your stay.
        </p>
        {calendarResult.ok ? (
          <AvailabilityCalendar days={calendarDays} from={todayIso} to={windowEnd} />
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

      {backLink}
    </Page>
  );
}
