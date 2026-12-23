import * as React from 'react';
import { cva, type VariantProps } from 'class-variance-authority';
import { cn } from 'cn';

const badgeVariants = cva(
  'inline-flex w-fit shrink-0 items-center rounded-full px-2.5 py-0.5 text-[11px] font-bold tracking-[0.04em] whitespace-nowrap uppercase',
  {
    variants: {
      variant: {
        owner: 'bg-primary-soft text-primary-dark',
        guest: 'bg-success-soft text-success',
        cover: 'bg-warning-soft text-warning',
        cancelled: 'bg-destructive-soft text-destructive',
        price: 'border bg-card px-3 py-1.5 text-sm text-foreground',
      },
    },
    defaultVariants: {
      variant: 'owner',
    },
  },
);

function Badge({
  className,
  variant,
  ...props
}: React.ComponentProps<'span'> & VariantProps<typeof badgeVariants>) {
  return (
    <span
      data-slot="badge"
      className={cn(badgeVariants({ variant }), className)}
      {...props}
    />
  );
}

export { Badge, badgeVariants };
