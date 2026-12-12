import { z } from 'zod';

// Form rules. Limits and messages mirror the backend's request contracts and its
// Validation attributes. Both the forms and the Server Actions use these schemas.

const requiredText = (label: string) => z.string().trim().min(1, `${label} is required.`);

/** Accepts the string of a number input; a blank one is missing rather than zero. */
const numberField = (schema: z.ZodNumber) =>
  z
    .union([z.string(), z.number()])
    .transform((value) => {
      if (typeof value === 'number') {
        return value;
      }
      return value.trim() === '' ? undefined : Number(value);
    })
    .pipe(schema);

const numberType = (label: string) =>
  z.number({
    error: (issue) =>
      issue.input === undefined ? `${label} is required.` : `${label} must be a number.`,
  });

const priceField = (label: string) => {
  const range = `${label} must be a positive amount between 0.01 and 1,000,000.`;
  return numberField(
    numberType(label)
      .min(0.01, range)
      .max(1_000_000, range)
      .refine(
        (value) => Number(value.toFixed(2)) === value,
        `${label} must be a positive amount with at most two decimal places.`,
      ),
  );
};

const emailField = requiredText('Email').regex(/^[^@\s]+@[^@\s]+$/, {
  error: 'Email must be a valid email address.',
});

export const idSchema = z.number().int().positive();

export const loginSchema = z.object({
  email: emailField,
  password: z.string().min(1, 'Password is required.'),
});

const PASSWORD_LENGTH = 'Password must be between 8 and 128 characters.';

export const registerSchema = z.object({
  name: requiredText('Name')
    .min(2, 'Name must be between 2 and 100 characters.')
    .max(100, 'Name must be between 2 and 100 characters.'),
  email: emailField.max(254, 'Email must not exceed 254 characters.'),
  password: z
    .string()
    .min(1, 'Password is required.')
    .min(8, PASSWORD_LENGTH)
    .max(128, PASSWORD_LENGTH)
    .refine(
      (value) => /\p{L}/u.test(value) && /\p{Nd}/u.test(value),
      'Password must contain at least one letter and one digit.',
    ),
  role: z.enum(['Guest', 'Owner']),
});

export const houseSchema = z.object({
  name: requiredText('Name')
    .min(2, 'Name must be between 2 and 100 characters.')
    .max(100, 'Name must be between 2 and 100 characters.'),
  description: requiredText('Description').max(
    2000,
    'Description must not exceed 2000 characters.',
  ),
  location: requiredText('Location').max(200, 'Location must not exceed 200 characters.'),
  capacity: numberField(
    numberType('Capacity')
      .int('Capacity must be a whole number.')
      .min(1, 'Capacity must be between 1 and 50 guests.')
      .max(50, 'Capacity must be between 1 and 50 guests.'),
  ),
  basePrice: priceField('Base price'),
  currency: z.string().length(3, 'Currency must be a 3-letter code.'),
});

export const specialPriceSchema = z
  .object({
    startDate: z.string().min(1, 'Start date is required.'),
    endDate: z.string().min(1, 'End date is required.'),
    price: priceField('Price'),
  })
  // ISO dates compare correctly as strings.
  .refine((value) => value.endDate >= value.startDate, {
    path: ['endDate'],
    error: 'The end date must be on or after the start date.',
    when: ({ value }) => {
      const dates = value as { startDate?: unknown; endDate?: unknown };
      return Boolean(dates.startDate && dates.endDate);
    },
  });

// "Values" is what the inputs hold (numbers as strings); "Input" is the parsed payload.
export type LoginInput = z.output<typeof loginSchema>;
export type RegisterInput = z.output<typeof registerSchema>;
export type HouseValues = z.input<typeof houseSchema>;
export type HouseInput = z.output<typeof houseSchema>;
export type SpecialPriceValues = z.input<typeof specialPriceSchema>;
export type SpecialPriceInput = z.output<typeof specialPriceSchema>;
