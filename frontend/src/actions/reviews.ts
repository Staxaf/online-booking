'use server';

import { revalidatePath } from 'next/cache';
import { z } from 'zod';

import { api, settle } from '@/lib/api';
import { idSchema } from '@/lib/schemas';
import type { ActionResult } from '@/lib/types';

// Review actions: the review form submits a rating and the review text for a completed
// stay through the two dedicated endpoints.

const submitReviewSchema = z.object({
  houseId: idSchema,
  bookingId: idSchema,
  rating: z
    .number()
    .int('The rating must be a whole number.')
    .min(1, 'Please choose a rating between 1 and 5 stars.')
    .max(5, 'The rating must be at most 5 stars.'),
  comment: z
    .string()
    .trim()
    .min(1, 'Please write a few words about your stay.')
    .max(2000, 'The review must not exceed 2000 characters.'),
});

/**
 * Submits the rating and the review text of a completed stay. The two endpoints are called
 * in sequence: when one part already exists (an earlier submission went through halfway),
 * that part counts as done and the other still goes through, so the form never gets stuck.
 */
export async function submitHouseReview(
  houseId: number,
  bookingId: number,
  rating: number,
  comment: string,
): Promise<ActionResult> {
  const parsed = submitReviewSchema.safeParse({ houseId, bookingId, rating, comment });
  if (!parsed.success) {
    return {
      ok: false,
      message: 'Validation failed',
      status: 400,
      errors: z.flattenError(parsed.error).fieldErrors,
    };
  }

  const input = parsed.data;

  const ratingResult = await settle(api(`/api/houses/${input.houseId}/ratings`, {
    method: 'POST',
    body: { bookingId: input.bookingId, value: input.rating },
  }));
  if (!ratingResult.ok && ratingResult.error.status !== 409) {
    const { message, status, errors } = ratingResult.error;
    return { ok: false, message, status, errors };
  }

  const reviewResult = await settle(api(`/api/houses/${input.houseId}/reviews`, {
    method: 'POST',
    body: { bookingId: input.bookingId, comment: input.comment },
  }));
  if (!reviewResult.ok) {
    const { message, status, errors } = reviewResult.error;
    return { ok: false, message, status, errors };
  }

  // Refreshes the house page: the new review and rating appear right away.
  revalidatePath('/', 'layout');
  return { ok: true };
}
