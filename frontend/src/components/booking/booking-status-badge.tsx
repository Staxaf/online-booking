import { Badge } from '@/components/ui/badge';
import type { BookingStatus } from '@/lib/types';

const VARIANTS = {
  Pending: 'cover',
  Confirmed: 'guest',
  Cancelled: 'cancelled',
} as const;

/** The lifecycle status of a booking: pending, confirmed or cancelled. */
export function BookingStatusBadge({ status }: { status: BookingStatus }) {
  return <Badge variant={VARIANTS[status]}>{status}</Badge>;
}
