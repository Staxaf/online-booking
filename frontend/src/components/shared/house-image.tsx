import Image from 'next/image';
import { cn } from 'cn';

interface HouseImageProps {
  src: string | null;
  alt: string;
  /** Rendered widths, so the browser can pick a fitting file. */
  sizes: string;
  /** Sets the aspect ratio and corners of the frame. */
  className?: string;
  /** Load right away: for images visible without scrolling. */
  eager?: boolean;
}

/** An uploaded photo cropped to its frame, or a placeholder when there is none. */
export function HouseImage({ src, alt, sizes, className, eager }: HouseImageProps) {
  return (
    <div
      className={cn(
        'relative grid place-items-center overflow-hidden bg-linear-160 from-[#e0f2fe] to-[#f8fafc] text-4xl',
        className,
      )}
    >
      {src ? (
        <Image
          fill
          src={src}
          alt={alt}
          sizes={sizes}
          loading={eager ? 'eager' : 'lazy'}
          className="object-cover"
        />
      ) : (
        '🏡'
      )}
    </div>
  );
}
