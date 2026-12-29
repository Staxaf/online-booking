import Link from 'next/link';

import { FavoriteToggle } from '@/components/houses/favorite-toggle';
import { HouseImage } from '@/components/shared/house-image';
import { Card } from '@/components/ui/card';
import type { House } from '@/lib/types';

export function HouseCard({
  house,
  eager,
  favorited = false,
  showFavoriteToggle = false,
}: {
  house: House;
  eager?: boolean;
  /** Whether the signed-in user has saved this house. */
  favorited?: boolean;
  /** Whether the heart toggle is rendered (only for signed-in users). */
  showFavoriteToggle?: boolean;
}) {
  return (
    <div className="relative">
      {showFavoriteToggle && (
        <FavoriteToggle houseId={house.id} initiallyFavorited={favorited} />
      )}
      <Link href={`/houses/${house.id}`} className="hover:underline">
        <Card className="flex h-full flex-col overflow-hidden p-0">
          <HouseImage
            src={house.primaryImageUrl}
            alt={house.name}
            sizes="(min-width: 1100px) 350px, (min-width: 640px) 50vw, 100vw"
            className="aspect-16/10"
            eager={eager}
          />
          <div className="flex flex-1 flex-col gap-1.5 px-4 pt-3.5 pb-4 text-[13px] text-muted-foreground">
            <h3 className="text-base font-bold text-primary">{house.name}</h3>
            <span>{house.location}</span>
            <span>Up to {house.capacity} guests</span>
            <div className="mt-auto flex items-baseline justify-between">
              <span>per night</span>
              <strong className="text-base text-primary">
                {house.basePrice} {house.currency}
              </strong>
            </div>
          </div>
        </Card>
      </Link>
    </div>
  );
}
