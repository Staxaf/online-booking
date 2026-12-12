import * as React from 'react';
import { cn } from 'cn';

function Input({ className, type, ...props }: React.ComponentProps<'input'>) {
  return (
    <input
      type={type}
      data-slot="input"
      className={cn(
        'h-9.5 w-full min-w-0 rounded-md border border-input bg-card px-3 py-1 text-sm transition-[color,box-shadow] outline-none placeholder:text-muted-foreground disabled:cursor-not-allowed disabled:opacity-60',
        'file:mr-3 file:h-full file:border-0 file:bg-transparent file:text-sm file:font-semibold file:text-foreground',
        'focus-visible:border-ring focus-visible:ring-2 focus-visible:ring-primary-soft',
        'aria-invalid:border-destructive aria-invalid:ring-destructive/20',
        className,
      )}
      {...props}
    />
  );
}

export { Input };
