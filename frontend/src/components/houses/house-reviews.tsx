import { LocalDate } from '@/components/shared/local-date';
import { Card, CardTitle } from '@/components/ui/card';
import type { HouseRatingSummary, Review } from '@/lib/types';
import { ReviewForm } from '@/components/houses/review-form';

// The reviews section of a house page: the average rating with the number of ratings, the
// reviews left by guests, and — for a guest with a completed, not yet reviewed stay — the
// form to leave a rating and a review.

interface HouseReviewsProps {
  reviews: Review[];
  rating: HouseRatingSummary;
  /** The completed stay the signed-in user could review; null hides the form. */
  reviewableBookingId: number | null;
  houseId: number;
}

function Stars({ average }: { average: number }) {
  const filled = Math.round(average);
  return (
    <span className="tracking-wide text-warning" aria-hidden>
      {'★'.repeat(filled)}
      <span className="text-muted-foreground/40">{'★'.repeat(5 - filled)}</span>
    </span>
  );
}

export function HouseReviews({
  reviews,
  rating,
  reviewableBookingId,
  houseId,
}: HouseReviewsProps) {
  const hasRatings = rating.ratingsCount > 0;

  return (
    <Card>
      <CardTitle>Reviews</CardTitle>

      <p className="flex flex-wrap items-baseline gap-2 py-1 text-sm">
        {hasRatings ? (
          <>
            <Stars average={rating.average} />
            <span className="font-semibold">{rating.average.toFixed(2)}</span>
            <span className="text-muted-foreground">
              · {rating.ratingsCount} {rating.ratingsCount === 1 ? 'rating' : 'ratings'}
            </span>
          </>
        ) : (
          <span className="text-muted-foreground">
            No ratings yet — guests can rate the house after their stay.
          </span>
        )}
      </p>

      {reviewableBookingId !== null && (
        <div className="py-2">
          <ReviewForm houseId={houseId} bookingId={reviewableBookingId} />
        </div>
      )}

      {reviews.length === 0 ? (
        <p className="py-3 text-sm text-muted-foreground">
          No written reviews yet.
        </p>
      ) : (
        <ul className="flex flex-col gap-4 py-3">
          {reviews.map((review) => (
            <li key={review.id} className="flex flex-col gap-1 border-t pt-3 first:border-none first:pt-0">
              <p className="flex flex-wrap items-baseline gap-x-2 text-sm">
                <span className="font-semibold">{review.author.name}</span>
                <span className="text-muted-foreground">
                  · <LocalDate value={review.createdAt} />
                </span>
              </p>
              <p className="wrap-anywhere text-sm text-foreground">{review.comment}</p>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}
