'use client';

import { useState, useTransition } from 'react';
import { Heart } from 'lucide-react';
import { toast } from 'sonner';

import { addFavorite, removeFavorite } from '@/actions/favorites';

// The heart that saves a house to the signed-in user's favorites. The state updates
// optimistically; when the request fails the previous state is restored and the reason is
// shown as a toast.

interface FavoriteToggleProps {
  houseId: number;
  initiallyFavorited: boolean;
  /** Bigger prominent variant for the house page header. */
  prominent?: boolean;
}

export function FavoriteToggle({ houseId, initiallyFavorited, prominent }: FavoriteToggleProps) {
  const [favorited, setFavorited] = useState(initiallyFavorited);
  const [pending, startTransition] = useTransition();

  function toggle() {
    const next = !favorited;
    setFavorited(next);

    startTransition(async () => {
      const result = next
        ? await addFavorite(houseId)
        : await removeFavorite(houseId);

      if (!result.ok) {
        // Roll the optimistic change back and show why it failed.
        setFavorited(!next);
        toast.error(result.message);
      }
    });
  }

  return (
    <button
      type="button"
      onClick={toggle}
      disabled={pending}
      aria-pressed={favorited}
      aria-label={favorited ? 'Remove from favorites' : 'Add to favorites'}
      title={favorited ? 'Remove from favorites' : 'Add to favorites'}
      className={
        prominent
          ? `flex size-10 items-center justify-center rounded-full border bg-card transition-colors hover:bg-muted ${
              favorited ? 'text-destructive' : 'text-muted-foreground'
            } ${pending ? 'opacity-60' : ''}`
          : `absolute top-2.5 right-2.5 z-10 flex size-9 items-center justify-center rounded-full border bg-card/90 backdrop-blur transition-colors hover:bg-card ${
              favorited ? 'text-destructive' : 'text-muted-foreground'
            } ${pending ? 'opacity-60' : ''}`
      }
    >
      <Heart className={prominent ? 'size-5' : 'size-4.5'} strokeWidth={2.5} fill={favorited ? 'currentColor' : 'none'} />
    </button>
  );
}
