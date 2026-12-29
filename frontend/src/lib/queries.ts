import 'server-only';

import { cache } from 'react';

import { api, ApiError } from '@/lib/api';
import type {
  AvailabilityCalendar,
  Booking,
  House,
  HouseDetail,
  HouseImage,
  Paged,
  SpecialPrice,
} from '@/lib/types';

// Reads used by the server components.

const PAGE_SIZE = 10;

/** Ids come from the URL; only plain numbers may become part of a backend path. */
function housePath(id: string) {
  if (!/^\d+$/.test(id)) {
    throw new ApiError('House not found.', 404);
  }
  return `/api/houses/${id}`;
}

export async function getHouses(page: number) {
  return api<Paged<House>>(`/api/houses?page=${page}&pageSize=${PAGE_SIZE}`);
}

/** The search filters of the catalog, mirroring the house search API parameters. */
export interface HouseSearchFilters {
  q?: string;
  guests?: number;
  checkIn?: string;
  checkOut?: string;
  minPrice?: number;
  maxPrice?: number;
}

/** True when at least one filter is set. */
export function hasHouseFilters(filters: HouseSearchFilters): boolean {
  return Boolean(
    filters.q ||
      filters.guests ||
      filters.checkIn ||
      filters.checkOut ||
      filters.minPrice !== undefined ||
      filters.maxPrice !== undefined,
  );
}

/** Searches houses by the given filters through the house search API. */
export async function searchHouses(filters: HouseSearchFilters, page: number) {
  const params = new URLSearchParams({ page: String(page), pageSize: String(PAGE_SIZE) });
  if (filters.q) {
    params.set('q', filters.q);
  }
  if (filters.guests) {
    params.set('guests', String(filters.guests));
  }
  if (filters.checkIn) {
    params.set('checkIn', filters.checkIn);
  }
  if (filters.checkOut) {
    params.set('checkOut', filters.checkOut);
  }
  if (filters.minPrice !== undefined) {
    params.set('minPrice', String(filters.minPrice));
  }
  if (filters.maxPrice !== undefined) {
    params.set('maxPrice', String(filters.maxPrice));
  }
  return api<Paged<House>>(`/api/houses/search?${params.toString()}`);
}

export async function getMyHouses() {
  return api<House[]>('/api/houses/mine');
}

/** Cached per render because the page and its metadata both need the house. */
export const getHouse = cache(async (id: string) => api<HouseDetail>(housePath(id)));

export async function getHouseImages(id: string) {
  return api<HouseImage[]>(`${housePath(id)}/images`);
}

export async function getSpecialPrices(id: string) {
  return api<SpecialPrice[]>(`${housePath(id)}/special-prices`);
}

/** The availability calendar of a house for a period (ISO dates, both ends inclusive). */
export async function getAvailabilityCalendar(id: string, from: string, to: string) {
  return api<AvailabilityCalendar>(
    `${housePath(id)}/availability-calendar?from=${from}&to=${to}`,
  );
}

/** The bookings of the signed-in user, newest first. */
export async function getMyBookings(page: number) {
  return api<Paged<Booking>>(`/api/bookings?page=${page}`);
}

/** The bookings of the owner's houses, newest first, optionally filtered by status and house. */
export async function getOwnerBookings(page: number, status?: string, houseId?: number) {
  const params = new URLSearchParams({ page: String(page) });
  if (status) {
    params.set('status', status);
  }
  if (houseId) {
    params.set('houseId', String(houseId));
  }
  return api<Paged<Booking>>(`/api/bookings/owner?${params.toString()}`);
}
