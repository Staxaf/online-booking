import { Link } from 'react-router-dom';
import { useAuth } from '../auth.jsx';

// Landing page shown to visitors. The public house catalog (added with the
// catalog task) replaces this hero as the home page content.

export default function Home() {
  const { user } = useAuth();

  return (
    <div className="page">
      <section className="hero">
        <h1>Find your next stay</h1>
        <p>
          Browse houses, check prices for your dates and book a stay — or list your own
          property and manage its pricing and photos.
        </p>
        {user ? (
          <Link className="btn" to="/">
            Browse houses
          </Link>
        ) : (
          <div className="row">
            <Link className="btn" to="/register">
              Create account
            </Link>
            <Link className="btn secondary" to="/login">
              Sign in
            </Link>
          </div>
        )}
      </section>

      <div className="card">
        <h2 className="card-title">How it works</h2>
        <p className="muted">
          Guests create an account, browse the catalog and see the total price for their
          dates. House owners register as owners, create houses, set base and special-date
          pricing and upload photos — everything through the REST API documented in
          Swagger.
        </p>
      </div>
    </div>
  );
}
