// Shapes of the backend API (backend/OnlineBooking.Api/Contracts).

export type Role = 'Guest' | 'Owner';

export interface User {
  id: number;
  name: string;
  email: string;
  role: Role;
  createdAt: string;
}

export interface AuthResponse {
  token: string;
  expiresInMinutes: number;
  user: User;
}

interface HouseBase {
  id: number;
  name: string;
  description: string;
  location: string;
  capacity: number;
  basePrice: number;
  currency: string;
  primaryImageUrl: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface House extends HouseBase {
  ownerId: number;
}

export interface HouseDetail extends HouseBase {
  owner: { id: number; name: string };
}

export interface HouseImage {
  id: number;
  houseId: number;
  fileName: string;
  url: string;
  isPrimary: boolean;
  createdAt: string;
}

export interface SpecialPrice {
  id: number;
  houseId: number;
  /** ISO date, e.g. 2026-12-24. Both ends are inclusive. */
  startDate: string;
  endDate: string;
  price: number;
  currency: string;
  createdAt: string;
  updatedAt: string;
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
  hasNext: boolean;
}

/** Availability status of one calendar date. */
export type CalendarStatus = 'available' | 'occupied' | 'blocked';

/** The availability calendar of a house: every date of a period with its status. */
export interface AvailabilityCalendar {
  houseId: number;
  from: string;
  to: string;
  dates: { date: string; status: CalendarStatus }[];
}

/** Lifecycle status of a booking. */
export type BookingStatus = 'Pending' | 'Confirmed' | 'Cancelled';

/** The booked house as embedded in booking responses. */
export interface BookingHouse {
  id: number;
  name: string;
  location: string;
  capacity: number;
  basePrice: number;
  currency: string;
  primaryImageUrl: string | null;
}

/** A booking of a house: period, guests, price breakdown and status. */
export interface Booking {
  id: number;
  house: BookingHouse;
  guest: { id: number; name: string };
  checkIn: string;
  checkOut: string;
  guests: number;
  status: BookingStatus;
  baseTotalPrice: number;
  discountAmount: number;
  totalPrice: number;
  currency: string;
  promoCode: string | null;
  createdAt: string;
  updatedAt: string;
  cancelledAt: string | null;
  cancelledBy: string | null;
}

/** The author of a review: only the display name is public. */
export interface ReviewAuthor {
  id: number;
  name: string;
}

/** A written review of a house left by a guest after a completed stay. */
export interface Review {
  id: number;
  houseId: number;
  author: ReviewAuthor;
  comment: string;
  createdAt: string;
}

/** The overall rating of a house: the average of all ratings and how many there are. */
export interface HouseRatingSummary {
  houseId: number;
  average: number;
  ratingsCount: number;
}

/** The calculated cost of a stay, shown before a booking is submitted (CostPreviewResponse). */
export interface CostPreview {
  checkIn: string;
  checkOut: string;
  nightsCount: number;
  nights: { date: string; price: number; isSpecial: boolean }[];
  total: number;
  baseTotal: number;
  currency: string;
}

/** A usable promo code with its discount details, for previewing the discount. */
export interface PromoCodeValidation {
  code: string;
  discountType: 'Fixed' | 'Percentage';
  discountValue: number;
}

/** Validation messages keyed by camel-cased field name. */
export type FieldErrors = Record<string, string[] | undefined>;

export interface ErrorBody {
  message?: string;
  errors?: FieldErrors | null;
}

/** Outcome of a Server Action. Failures are returned, because Next hides thrown messages. */
export type ActionResult =
  { ok: true } | { ok: false; message: string; status: number; errors: FieldErrors };

/** Outcome of a Server Action that returns data on success. */
export type DataActionResult<T> =
  | { ok: true; data: T }
  | { ok: false; message: string; status: number; errors: FieldErrors };
