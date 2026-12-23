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
