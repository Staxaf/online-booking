import type { ComponentProps } from 'react';
import type { FieldError as FormFieldError } from 'react-hook-form';

import { Field, FieldError, FieldLabel } from '@/components/ui/field';
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';

// Labelled inputs for React Hook Form: <FormTextField label="Name" {...register('name')} />

interface FormFieldProps {
  name: string;
  label: string;
  error?: FormFieldError;
}

function describe({ name, error }: Pick<FormFieldProps, 'name' | 'error'>) {
  return {
    id: name,
    name,
    'aria-invalid': Boolean(error),
    'aria-describedby': error ? `${name}-error` : undefined,
  };
}

export function FormTextField({
  name,
  label,
  error,
  ...props
}: FormFieldProps & ComponentProps<'input'>) {
  return (
    <Field>
      <FieldLabel htmlFor={name}>{label}</FieldLabel>
      <Input {...describe({ name, error })} {...props} />
      <FieldError id={`${name}-error`}>{error?.message}</FieldError>
    </Field>
  );
}

export function FormTextareaField({
  name,
  label,
  error,
  ...props
}: FormFieldProps & ComponentProps<'textarea'>) {
  return (
    <Field>
      <FieldLabel htmlFor={name}>{label}</FieldLabel>
      <Textarea {...describe({ name, error })} {...props} />
      <FieldError id={`${name}-error`}>{error?.message}</FieldError>
    </Field>
  );
}
