'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { zodResolver } from '@hookform/resolvers/zod';
import { useForm } from 'react-hook-form';

import { login } from '@/actions/auth';
import { Form, FormActions } from '@/components/shared/form';
import { FormTextField } from '@/components/shared/form-text-field';
import { ErrorAlert } from '@/components/ui/alert';
import { Button } from '@/components/ui/button';
import { applyServerErrors } from '@/lib/form-errors';
import { loginSchema } from '@/lib/schemas';

/** Email + password. Afterwards the user returns to the page they came from (`next`). */
export function LoginForm({ next }: { next: string }) {
  const router = useRouter();
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '' },
  });

  const onSubmit = handleSubmit(async (values) => {
    const result = await login(values);
    if (result.ok) {
      router.replace(next);
    } else {
      applyServerErrors(result, setError, ['email', 'password']);
    }
  });

  return (
    <>
      <ErrorAlert>{errors.root?.message}</ErrorAlert>
      <Form onSubmit={onSubmit}>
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
          autoComplete="current-password"
          placeholder="Your password"
          error={errors.password}
          {...register('password')}
        />
        <FormActions>
          <Button type="submit" disabled={isSubmitting}>
            {isSubmitting ? 'Signing in…' : 'Sign in'}
          </Button>
          <span className="text-muted-foreground">
            No account yet?{' '}
            <Link href="/register" className="text-primary hover:underline">
              Create one
            </Link>
          </span>
        </FormActions>
      </Form>
    </>
  );
}
