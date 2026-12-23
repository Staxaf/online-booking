'use client';

import { useRouter, useSearchParams } from 'next/navigation';

import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import type { House } from '@/lib/types';

// The house filter of the owner booking inbox: choosing a house reloads the list with the
// filter applied, keeping the current status filter.

interface OwnerBookingsHouseFilterProps {
  houses: House[];
  houseId: number | null;
}

export function OwnerBookingsHouseFilter({
  houses,
  houseId,
}: OwnerBookingsHouseFilterProps) {
  const router = useRouter();
  const searchParams = useSearchParams();

  function applyFilter(nextHouseId: string) {
    const params = new URLSearchParams(searchParams.toString());
    params.delete('page');
    if (nextHouseId === 'all') {
      params.delete('houseId');
    } else {
      params.set('houseId', nextHouseId);
    }
    const query = params.toString();
    router.push(query ? `/bookings/owner?${query}` : '/bookings/owner');
  }

  return (
    <Select
      value={houseId === null ? 'all' : String(houseId)}
      onValueChange={applyFilter}
    >
      <SelectTrigger className="w-[220px]" aria-label="Filter by house">
        <SelectValue />
      </SelectTrigger>
      <SelectContent>
        <SelectItem value="all">All houses</SelectItem>
        {houses.map((house) => (
          <SelectItem key={house.id} value={String(house.id)}>
            {house.name}
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  );
}
