'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { zodResolver } from '@hookform/resolvers/zod';
import { Controller, useForm } from 'react-hook-form';

import { register as registerAccount } from '@/actions/auth';
import { Form, FormActions } from '@/components/shared/form';
import { FormTextField } from '@/components/shared/form-text-field';
import { ErrorAlert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { Field, FieldError } from '@/components/ui/field';
import { Label } from '@/components/ui/label';
import { RadioGroup, RadioGroupItem } from '@/components/ui/radio-group';
import { applyServerErrors } from '@/lib/form-errors';
import { registerSchema, type RegisterInput } from '@/lib/schemas';

const ROLES = [
  { value: 'Guest', label: 'Guest — book stays' },
  { value: 'Owner', label: 'Owner — list houses' },
] as const;

/**
 * A single form for both roles. The account becomes either a Guest (booking houses) or
 * an Owner (listing houses); the choice cannot be changed later in Sprint 1.
 */
export function RegisterForm() {
  const router = useRouter();
  const {
    register,
    control,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<RegisterInput>({
    resolver: zodResolver(registerSchema),
    defaultValues: { name: '', email: '', password: '', role: 'Guest' },
  });

  const onSubmit = handleSubmit(async (values) => {
    const result = await registerAccount(values);
    if (result.ok) {
      router.replace('/');
    } else {
      applyServerErrors(result, setError, ['name', 'email', 'password', 'role']);
    }
  });

  return (
    <>
      <ErrorAlert>{errors.root?.message}</ErrorAlert>
      <Form onSubmit={onSubmit}>
        <FormTextField
          label="Name"
          autoComplete="name"
          placeholder="Illia Kostiuk"
          error={errors.name}
          {...register('name')}
        />
        <FormTextField
          label="Email"
          type="email"
          autoComplete="email"
          placeholder="you@example.com"
          error={errors.email}
          {...register('email')}
        />
        <FormTextField
          label="Password"
          type="password"
          autoComplete="new-password"
          placeholder="At least 8 characters"
          error={errors.password}
          {...register('password')}
        />
        <Field>
          <span id="role-label" className="text-[13px] font-semibold">
            Account type
          </span>
          <Controller
            control={control}
            name="role"
            render={({ field }) => (
              <RadioGroup
                aria-labelledby="role-label"
                className="grid-cols-2 gap-2.5"
                name={field.name}
                value={field.value}
                onValueChange={field.onChange}
                onBlur={field.onBlur}
              >
                {ROLES.map((role) => (
                  <Label
                    key={role.value}
                    className="cursor-pointer justify-center rounded-lg border p-2.5 has-data-[state=checked]:border-primary has-data-[state=checked]:bg-primary-soft"
                  >
                    <RadioGroupItem value={role.value} className="bg-card" />
                    {role.label}
                  </Label>
                ))}
              </RadioGroup>
            )}
          />
          <FieldError>{errors.role?.message}</FieldError>
        </Field>
        <FormActions>
          <Button type="submit" disabled={isSubmitting}>
            {isSubmitting ? 'Creating account…' : 'Create account'}
          </Button>
          <span className="text-muted-foreground">
            Already registered?{' '}
            <Link href="/login" className="text-primary hover:underline">
              Sign in
            </Link>
          </span>
        </FormActions>
      </Form>
    </>
  );
}
