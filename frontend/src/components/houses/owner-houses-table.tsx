'use client';

import Link from 'next/link';

import { deleteHouse } from '@/actions/houses';
import { ConfirmDialog } from '@/components/shared/confirm-dialog';
import { useAction } from '@/components/shared/use-action';
import { ErrorAlert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import type { House } from '@/lib/types';

/**
 * The owner's houses with entry points for editing and deleting. The API refuses to
 * delete a house with active bookings (Sprint 2 feature); that error is shown here.
 */
export function OwnerHousesTable({ houses }: { houses: House[] }) {
  const { run, pending, error } = useAction();

  return (
    <>
      <ErrorAlert>{error}</ErrorAlert>
      <Card>
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Name</TableHead>
              <TableHead>Location</TableHead>
              <TableHead>Capacity</TableHead>
              <TableHead>Base price</TableHead>
              <TableHead>
                <span className="sr-only">Actions</span>
              </TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {houses.map((house) => (
              <TableRow key={house.id}>
                <TableCell className="font-bold">{house.name}</TableCell>
                <TableCell className="text-muted-foreground">{house.location}</TableCell>
                <TableCell>{house.capacity} guests</TableCell>
                <TableCell>
                  {house.basePrice} {house.currency} / night
                </TableCell>
                <TableCell>
                  <div className="flex items-center gap-2.5">
                    <Button asChild variant="secondary" size="sm">
                      <Link href={`/my-houses/${house.id}/edit`}>Edit</Link>
                    </Button>
                    <Button asChild variant="secondary" size="sm">
                      <Link href={`/my-houses/${house.id}/pricing`}>Pricing</Link>
                    </Button>
                    <Button asChild variant="secondary" size="sm">
                      <Link href={`/my-houses/${house.id}/photos`}>Photos</Link>
                    </Button>
                    <ConfirmDialog
                      title={`Delete “${house.name}”?`}
                      description="This cannot be undone."
                      confirmLabel="Delete"
                      onConfirm={() => run(() => deleteHouse(house.id), 'House deleted.')}
                    >
                      <Button variant="ghost" size="sm" disabled={pending}>
                        Delete
                      </Button>
                    </ConfirmDialog>
                  </div>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </Card>
    </>
  );
}
