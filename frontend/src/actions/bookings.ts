'use server';

import { z } from 'zod';

import { api } from '@/lib/api';
import { runAction, runDataAction } from '@/lib/run-action';
import { idSchema } from '@/lib/schemas';
import type {
  ActionResult,
  Booking,
  CostPreview,
  DataActionResult,
  PromoCodeValidation,
} from '@/lib/types';

// Booking actions: the cost preview shown while the guest picks dates, and the creation of
// the booking itself. The payload already carries the applied promo code field; entering
// and validating codes arrives with the promo code tasks.

const isoDate = z
  .string()
  .regex(/^\d{4}-\d{2}-\d{2}$/, 'Dates must be in YYYY-MM-DD format.');

const periodSchema = z
  .object({
    houseId: idSchema,
    checkIn: isoDate,
    checkOut: isoDate,
  })
  .refine((value) => value.checkOut > value.checkIn, {
    path: ['checkOut'],
    message: 'Check-out must be after check-in.',
  });

/** The calculated cost of a stay: per-night breakdown and total, before the booking is made. */
export async function previewStayCost(
  houseId: number,
  checkIn: string,
  checkOut: string,
): Promise<DataActionResult<CostPreview>> {
  return runDataAction(periodSchema, { houseId, checkIn, checkOut }, (input) =>
    api<CostPreview>(
      `/api/houses/${input.houseId}/cost-preview?checkIn=${input.checkIn}&checkOut=${input.checkOut}`,
    ),
  );
}

const promoCodeSchema = z.object({
  code: z
    .string()
    .trim()
    .min(1, 'Enter a promo code.')
    .max(50, 'The promo code must not exceed 50 characters.'),
});

/**
 * Validates a promo code for the signed-in user without consuming it: on success the
 * discount details are returned so the booking flow can preview the discount.
 */
export async function validatePromoCode(
  code: string,
): Promise<DataActionResult<PromoCodeValidation>> {
  return runDataAction(promoCodeSchema, { code }, (input) =>
    api<PromoCodeValidation>('/api/promo-codes/validate', {
      method: 'POST',
      body: { code: input.code },
    }),
  );
}

const createBookingSchema = periodSchema.and(
  z.object({
    guests: z
      .number()
      .int('The number of guests must be a whole number.')
      .min(1, 'At least one guest is required.')
      .max(50, 'The number of guests must be between 1 and 50.'),
    promoCode: z.string().nullable(),
  }),
);

/** Creates a booking request for the signed-in guest; the booking starts as pending. */
export async function createBooking(
  houseId: number,
  checkIn: string,
  checkOut: string,
  guests: number,
  promoCode: string | null,
): Promise<DataActionResult<Booking>> {
  return runDataAction(
    createBookingSchema,
    { houseId, checkIn, checkOut, guests, promoCode },
    (input) =>
      api<Booking>('/api/bookings', {
        method: 'POST',
        body: {
          houseId: input.houseId,
          checkIn: input.checkIn,
          checkOut: input.checkOut,
          guests: input.guests,
          promoCode: input.promoCode,
        },
      }),
    { revalidate: true },
  );
}

/** Cancels a booking of the signed-in user (their own request); the dates become free again. */
export async function cancelMyBooking(bookingId: number): Promise<ActionResult> {
  const schema = z.object({ bookingId: idSchema });
  return runAction(schema, { bookingId }, (input) =>
    api(`/api/bookings/${input.bookingId}/cancel`, { method: 'POST' }),
  );
}

/** Confirms a pending booking of the owner's house; the covered dates become blocked. */
export async function confirmBooking(bookingId: number): Promise<ActionResult> {
  const schema = z.object({ bookingId: idSchema });
  return runAction(schema, { bookingId }, (input) =>
    api(`/api/bookings/${input.bookingId}/confirm`, { method: 'POST' }),
  );
}

/** Cancels a booking of the owner's house (pending or confirmed); the dates are released. */
export async function cancelBookingAsOwner(bookingId: number): Promise<ActionResult> {
  const schema = z.object({ bookingId: idSchema });
  return runAction(schema, { bookingId }, (input) =>
    api(`/api/bookings/${input.bookingId}/cancel`, { method: 'POST' }),
  );
}
