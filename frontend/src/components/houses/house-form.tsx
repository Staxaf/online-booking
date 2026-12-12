'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { zodResolver } from '@hookform/resolvers/zod';
import { Controller, useForm } from 'react-hook-form';
import { toast } from 'sonner';

import { createHouse, updateHouse } from '@/actions/houses';
import { Form, FormActions, FormRow } from '@/components/shared/form';
import { FormTextareaField, FormTextField } from '@/components/shared/form-text-field';
import { PageHeader } from '@/components/shared/page-header';
import { ErrorAlert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Field, FieldError, FieldLabel } from '@/components/ui/field';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { applyServerErrors } from '@/lib/form-errors';
import { houseSchema, type HouseInput, type HouseValues } from '@/lib/schemas';
import type { HouseDetail } from '@/lib/types';

const CURRENCIES = [
  { value: 'USD', label: 'USD — US dollar' },
  { value: 'EUR', label: 'EUR — euro' },
  { value: 'UAH', label: 'UAH — hryvnia' },
];

const EMPTY: HouseValues = {
  name: '',
  description: '',
  location: '',
  capacity: 2,
  basePrice: '',
  currency: 'USD',
};

/** Create and edit form of a house: with `house` it edits that one. */
export function HouseForm({ house }: { house?: HouseDetail }) {
  const router = useRouter();
  const {
    register,
    control,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<HouseValues, unknown, HouseInput>({
    resolver: zodResolver(houseSchema),
    defaultValues: house
      ? {
          name: house.name,
          description: house.description,
          location: house.location,
          capacity: house.capacity,
          basePrice: house.basePrice,
          currency: house.currency,
        }
      : EMPTY,
  });

  // The API accepts any currency code; keep an unlisted one selectable so that
  // saving the form does not change it.
  const currencies =
    house && !CURRENCIES.some(({ value }) => value === house.currency)
      ? [...CURRENCIES, { value: house.currency, label: house.currency }]
      : CURRENCIES;

  const onSubmit = handleSubmit(async (values) => {
    const result = house
      ? await updateHouse(house.id, values)
      : await createHouse(values);
    if (result.ok) {
      toast.success(house ? 'Changes saved.' : 'House created.');
      router.replace('/my-houses');
    } else {
      applyServerErrors(result, setError, [
        'name',
        'description',
        'location',
        'capacity',
        'basePrice',
        'currency',
      ]);
    }
  });

  return (
    <Card className="flex flex-col gap-4">
      <PageHeader
        title={house ? 'Edit house' : 'New house'}
        subtitle="Basic information and the base price per night. Special dates and photos are managed on the house screens after creation."
      />
      <ErrorAlert>{errors.root?.message}</ErrorAlert>
      <Form className="max-w-[640px]" onSubmit={onSubmit}>
        <FormTextField
          label="Name"
          placeholder="Sunny Lakeside Cabin"
          error={errors.name}
          {...register('name')}
        />
        <FormTextareaField
          label="Description"
          rows={4}
          placeholder="What makes the house special: rooms, view, sauna…"
          error={errors.description}
          {...register('description')}
        />
        <FormTextField
          label="Location"
          placeholder="Lake View Road 12, Carpathians"
          error={errors.location}
          {...register('location')}
        />
        <FormRow>
          <FormTextField
            label="Capacity (guests)"
            type="number"
            min={1}
            max={50}
            error={errors.capacity}
            {...register('capacity')}
          />
          <FormTextField
            label="Base price per night"
            type="number"
            min={0.01}
            step={0.01}
            placeholder="95.50"
            error={errors.basePrice}
            {...register('basePrice')}
          />
        </FormRow>
        <Field>
          <FieldLabel htmlFor="currency">Currency</FieldLabel>
          <Controller
            control={control}
            name="currency"
            render={({ field }) => (
              <Select
                name={field.name}
                value={field.value}
                onValueChange={field.onChange}
              >
                <SelectTrigger
                  id="currency"
                  ref={field.ref}
                  onBlur={field.onBlur}
                  aria-invalid={Boolean(errors.currency)}
                >
                  <SelectValue />
                </SelectTrigger>
                <SelectContent position="popper">
                  {currencies.map((currency) => (
                    <SelectItem key={currency.value} value={currency.value}>
                      {currency.label}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>
            )}
          />
          <FieldError>{errors.currency?.message}</FieldError>
        </Field>
        <FormActions>
          <Button type="submit" disabled={isSubmitting}>
            {isSubmitting ? 'Saving…' : house ? 'Save changes' : 'Create house'}
          </Button>
          <Button asChild variant="secondary">
            <Link href="/my-houses">Cancel</Link>
          </Button>
        </FormActions>
      </Form>
    </Card>
  );
}
