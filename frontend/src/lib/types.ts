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

/** Validation messages keyed by camel-cased field name. */
export type FieldErrors = Record<string, string[] | undefined>;

export interface ErrorBody {
  message?: string;
  errors?: FieldErrors | null;
}

/** Outcome of a Server Action. Failures are returned, because Next hides thrown messages. */
export type ActionResult =
  { ok: true } | { ok: false; message: string; status: number; errors: FieldErrors };
