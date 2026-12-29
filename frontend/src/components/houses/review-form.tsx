'use client';

import { useState } from 'react';
import { toast } from 'sonner';

import { submitHouseReview } from '@/actions/reviews';
import { Button } from '@/components/ui/button';

// The review form of a completed stay: a 1..5 star rating and the review text, submitted
// together for the booking the guest made at this house.

interface ReviewFormProps {
  houseId: number;
  /** The completed stay the review belongs to. */
  bookingId: number;
}

export function ReviewForm({ houseId, bookingId }: ReviewFormProps) {
  const [rating, setRating] = useState(0);
  const [hovered, setHovered] = useState(0);
  const [comment, setComment] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (rating < 1) {
      setError('Please choose a rating between 1 and 5 stars.');
      return;
    }

    if (comment.trim().length === 0) {
      setError('Please write a few words about your stay.');
      return;
    }

    setSubmitting(true);
    setError(null);

    const result = await submitHouseReview(houseId, bookingId, rating, comment.trim());
    setSubmitting(false);

    if (result.ok) {
      toast.success('Thank you for your review!');
      // The revalidation refreshes the page; the form is replaced by the new review.
    } else {
      setError(result.message);
    }
  }

  return (
    <form
      onSubmit={handleSubmit}
      className="flex flex-col gap-3 rounded-xl border bg-muted/30 p-4"
    >
      <span className="text-sm font-semibold">Share your experience</span>

      <div className="flex items-center gap-1" role="radiogroup" aria-label="Your rating">
        {[1, 2, 3, 4, 5].map((star) => {
          const active = star <= (hovered || rating);
          return (
            <button
              key={star}
              type="button"
              role="radio"
              aria-checked={rating === star}
              aria-label={`${star} ${star === 1 ? 'star' : 'stars'}`}
              onMouseEnter={() => setHovered(star)}
              onMouseLeave={() => setHovered(0)}
              onClick={() => setRating(star)}
              className={`px-0.5 text-2xl leading-none transition-transform hover:scale-110 ${
                active ? 'text-warning' : 'text-muted-foreground/40'
              }`}
            >
              ★
            </button>
          );
        })}
      </div>

      <textarea
        value={comment}
        onChange={(event) => setComment(event.target.value)}
        rows={3}
        maxLength={2000}
        placeholder="What did you like about the house and the stay?"
        className="w-full resize-y rounded-md border bg-card px-3 py-2 text-sm outline-none focus-visible:border-primary"
        aria-invalid={Boolean(error)}
      />

      {error && <p className="text-sm text-destructive">{error}</p>}

      <Button type="submit" size="sm" className="w-fit" disabled={submitting}>
        {submitting ? 'Submitting…' : 'Submit review'}
      </Button>
    </form>
  );
}
