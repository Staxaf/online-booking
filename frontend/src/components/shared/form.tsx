import type { ComponentProps } from 'react';
import { cn } from 'cn';

/**
 * Form layout. Validation is done by React Hook Form, hence noValidate. The method only
 * matters when a form is submitted before the page is interactive: the default GET would
 * put the values, passwords included, into the URL.
 */
export function Form({ className, ...props }: ComponentProps<'form'>) {
  return (
    <form
      method="post"
      noValidate
      className={cn('flex max-w-[440px] flex-col gap-3.5', className)}
      {...props}
    />
  );
}

export function FormRow(props: ComponentProps<'div'>) {
  return <div className="grid items-start gap-3 sm:grid-cols-2" {...props} />;
}

export function FormActions(props: ComponentProps<'div'>) {
  return <div className="flex flex-wrap items-center gap-2.5" {...props} />;
}
