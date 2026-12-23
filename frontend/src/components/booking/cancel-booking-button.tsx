'use client';

import { useState } from 'react';

import { cancelMyBooking } from '@/actions/bookings';
import { ConfirmDialog } from '@/components/shared/confirm-dialog';
import { useAction } from '@/components/shared/use-action';
import { Button } from '@/components/ui/button';

// The guest's cancel action for their own booking, with a confirmation step. When the
// cancellation is impossible (for example the booking is already cancelled) or fails, the
// restriction is shown next to the button.

interface CancelBookingButtonProps {
  bookingId: number;
}

export function CancelBookingButton({ bookingId }: CancelBookingButtonProps) {
  const cancellation = useAction();
  const [confirmed, setConfirmed] = useState(false);

  return (
    <div className="flex flex-col items-start gap-1.5 sm:items-end">
      <ConfirmDialog
        title="Cancel this booking?"
        description="The booking will be cancelled and its dates will become available to other guests again. This cannot be undone."
        confirmLabel="Cancel booking"
        onConfirm={() => {
          setConfirmed(true);
          cancellation.run(() => cancelMyBooking(bookingId), 'Booking cancelled.');
        }}
      >
        <Button variant="ghost" size="sm" disabled={cancellation.pending}>
          {cancellation.pending ? 'Cancelling…' : 'Cancel booking'}
        </Button>
      </ConfirmDialog>

      {confirmed && cancellation.error && (
        <p className="text-xs text-destructive">{cancellation.error}</p>
      )}
    </div>
  );
}
