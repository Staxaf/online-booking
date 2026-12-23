'use client';

import { cancelBookingAsOwner, confirmBooking } from '@/actions/bookings';
import { ConfirmDialog } from '@/components/shared/confirm-dialog';
import { useAction } from '@/components/shared/use-action';
import { Button } from '@/components/ui/button';
import type { BookingStatus } from '@/lib/types';

// The owner's actions on a booking request: confirming a pending request blocks its dates,
// cancelling an active one releases them. Restrictions and failures (for example dates
// already taken by another confirmed booking) are shown next to the buttons.

interface OwnerBookingActionsProps {
  bookingId: number;
  status: BookingStatus;
}

export function OwnerBookingActions({ bookingId, status }: OwnerBookingActionsProps) {
  const action = useAction();

  return (
    <div className="flex flex-col items-start gap-1">
      <div className="flex items-center gap-1.5">
        {status === 'Pending' && (
          <Button
            size="sm"
            disabled={action.pending}
            onClick={() =>
              action.run(() => confirmBooking(bookingId), 'Booking confirmed.')
            }
          >
            {action.pending ? 'Working…' : 'Confirm'}
          </Button>
        )}

        {status !== 'Cancelled' && (
          <ConfirmDialog
            title="Cancel this booking?"
            description="The booking will be cancelled and its dates will become available to other guests again. The guest sees the cancelled status. This cannot be undone."
            confirmLabel="Cancel booking"
            onConfirm={() =>
              action.run(() => cancelBookingAsOwner(bookingId), 'Booking cancelled.')
            }
          >
            <Button variant="ghost" size="sm" disabled={action.pending}>
              Cancel
            </Button>
          </ConfirmDialog>
        )}
      </div>

      {action.error && <p className="text-xs text-destructive">{action.error}</p>}
    </div>
  );
}
