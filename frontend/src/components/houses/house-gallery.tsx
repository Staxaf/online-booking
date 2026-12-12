import type { ReactNode } from 'react';

import { HouseImage } from '@/components/shared/house-image';
import { Badge } from '@/components/ui/badge';
import type { HouseImage as Photo } from '@/lib/types';

interface HouseGalleryProps {
  images: Photo[];
  /** Buttons shown under a photo. */
  renderActions?: (image: Photo) => ReactNode;
}

/** Photo grid, used by the public details and the owner's photo screen. */
export function HouseGallery({ images, renderActions }: HouseGalleryProps) {
  return (
    <div className="grid grid-cols-[repeat(auto-fill,minmax(180px,1fr))] gap-3">
      {images.map((image) => (
        <div
          key={image.id}
          className="relative overflow-hidden rounded-[10px] border bg-card"
        >
          <HouseImage
            src={image.url}
            alt={image.fileName}
            sizes="(min-width: 640px) 260px, 100vw"
            className="aspect-4/3"
          />
          {image.isPrimary && (
            <Badge variant="cover" className="absolute top-2 left-2">
              Cover
            </Badge>
          )}
          {renderActions && (
            <div className="flex gap-2 px-2.5 pt-2 pb-2.5 *:flex-1">
              {renderActions(image)}
            </div>
          )}
        </div>
      ))}
    </div>
  );
}
