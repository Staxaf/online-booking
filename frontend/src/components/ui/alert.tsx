import * as React from 'react';
import { cn } from 'cn';

/** Inline error message. Renders nothing without content, so callers can pass it directly. */
function ErrorAlert({ className, children, ...props }: React.ComponentProps<'div'>) {
  if (!children) {
    return null;
  }

  return (
    <div
      role="alert"
      data-slot="alert"
      className={cn(
        'rounded-lg bg-destructive-soft px-3.5 py-2.5 text-sm text-destructive',
        className,
      )}
      {...props}
    >
      {children}
    </div>
  );
}

export { ErrorAlert };
