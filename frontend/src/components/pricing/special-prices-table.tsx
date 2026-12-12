import { ConfirmDialog } from '@/components/shared/confirm-dialog';
import { Button } from '@/components/ui/button';
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table';
import type { SpecialPrice } from '@/lib/types';

const DAY_MS = 1000 * 60 * 60 * 24;

/** Both ends of the period are inclusive. */
function countNights({ startDate, endDate }: SpecialPrice) {
  return Math.round((Date.parse(endDate) - Date.parse(startDate)) / DAY_MS) + 1;
}

interface SpecialPricesTableProps {
  prices: SpecialPrice[];
  disabled: boolean;
  onRemove: (price: SpecialPrice) => void;
}

export function SpecialPricesTable({
  prices,
  disabled,
  onRemove,
}: SpecialPricesTableProps) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Period</TableHead>
          <TableHead>Nights</TableHead>
          <TableHead>Price</TableHead>
          <TableHead>
            <span className="sr-only">Actions</span>
          </TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {prices.map((special) => (
          <TableRow key={special.id}>
            <TableCell>
              {special.startDate} → {special.endDate}
            </TableCell>
            <TableCell>{countNights(special)}</TableCell>
            <TableCell>
              <strong>
                {special.price} {special.currency}
              </strong>{' '}
              <span className="text-muted-foreground">/ night</span>
            </TableCell>
            <TableCell>
              <ConfirmDialog
                title={`Remove the special price for ${special.startDate} – ${special.endDate}?`}
                description="The base price will apply to these nights again."
                confirmLabel="Remove"
                onConfirm={() => onRemove(special)}
              >
                <Button variant="ghost" size="sm" disabled={disabled}>
                  Remove
                </Button>
              </ConfirmDialog>
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
