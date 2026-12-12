'use client';

import Link from 'next/link';
import { zodResolver } from '@hookform/resolvers/zod';
import { useForm } from 'react-hook-form';
import { toast } from 'sonner';

import { addSpecialPrice, removeSpecialPrice } from '@/actions/prices';
import { SpecialPricesTable } from '@/components/pricing/special-prices-table';
import { Form, FormActions, FormRow } from '@/components/shared/form';
import { FormTextField } from '@/components/shared/form-text-field';
import { useAction } from '@/components/shared/use-action';
import { ErrorAlert } from '@/components/ui/alert';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardTitle } from '@/components/ui/card';
import { applyServerErrors } from '@/lib/form-errors';
import {
  specialPriceSchema,
  type SpecialPriceInput,
  type SpecialPriceValues,
} from '@/lib/schemas';
import type { HouseDetail, SpecialPrice } from '@/lib/types';

interface PricingManagerProps {
  house: HouseDetail;
  prices: SpecialPrice[];
}

/**
 * The base rate per night (edited through the house form) and the special-date rates
 * that override it for date ranges (holidays, weekends, seasonal prices).
 */
export function PricingManager({ house, prices }: PricingManagerProps) {
  const removal = useAction();
  const {
    register,
    handleSubmit,
    reset,
    setError,
    clearErrors,
    formState: { errors, isSubmitting },
  } = useForm<SpecialPriceValues, unknown, SpecialPriceInput>({
    resolver: zodResolver(specialPriceSchema),
    defaultValues: { startDate: '', endDate: '', price: '' },
  });

  const onSubmit = handleSubmit(async (values) => {
    removal.clearError();
    const result = await addSpecialPrice(house.id, values);
    if (result.ok) {
      reset();
      toast.success('Special price added.');
    } else {
      applyServerErrors(result, setError, ['startDate', 'endDate', 'price']);
    }
  });

  function remove(price: SpecialPrice) {
    clearErrors('root');
    removal.run(() => removeSpecialPrice(house.id, price.id), 'Special price removed.');
  }

  return (
    <>
      <ErrorAlert>{errors.root?.message ?? removal.error}</ErrorAlert>

      <Card className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <CardTitle>Base price</CardTitle>
          <p className="text-muted-foreground">
            Applied to every night without a special rate.
          </p>
        </div>
        <div className="flex items-center gap-2.5">
          <Badge variant="price">
            {house.basePrice} {house.currency} / night
          </Badge>
          <Button asChild variant="secondary" size="sm">
            <Link href={`/my-houses/${house.id}/edit`}>Edit</Link>
          </Button>
        </div>
      </Card>

      <Card className="flex flex-col gap-3">
        <CardTitle className="mb-0">Special prices</CardTitle>
        <Form onSubmit={onSubmit}>
          <FormRow>
            <FormTextField
              label="From (inclusive)"
              type="date"
              error={errors.startDate}
              {...register('startDate')}
            />
            <FormTextField
              label="To (inclusive)"
              type="date"
              error={errors.endDate}
              {...register('endDate')}
            />
          </FormRow>
          <FormTextField
            label={`Price per night (${house.currency})`}
            type="number"
            min={0.01}
            step={0.01}
            placeholder="120.00"
            error={errors.price}
            {...register('price')}
          />
          <FormActions>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? 'Adding…' : 'Add special price'}
            </Button>
          </FormActions>
        </Form>

        {prices.length > 0 ? (
          <SpecialPricesTable
            prices={prices}
            disabled={removal.pending}
            onRemove={remove}
          />
        ) : (
          <p className="text-muted-foreground">
            No special prices yet — add one to override the base rate for a period (for
            example holidays or high season).
          </p>
        )}
      </Card>
    </>
  );
}
