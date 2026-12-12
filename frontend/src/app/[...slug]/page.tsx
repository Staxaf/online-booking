import { redirect } from 'next/navigation';

// Unknown addresses lead to the catalog.
export default function UnknownPage() {
  redirect('/');
}
