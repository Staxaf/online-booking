import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api.js';

// Public house catalog: the home page of the application. Every visitor sees
// the latest houses with their cover photo, location, capacity and base price.
// The list is paged (ten houses per page).

const PAGE_SIZE = 10;

function HouseCard({ house }) {
  return (
    <Link to={`/houses/${house.id}`} className="card grid-item">
      {house.primaryImageUrl ? (
        <img className="house-cover" src={house.primaryImageUrl} alt={house.name} />
      ) : (
        <div className="house-cover-placeholder">🏡</div>
      )}
      <div className="house-card-body">
        <h3>{house.name}</h3>
        <span className="muted">{house.location}</span>
        <span className="muted">Up to {house.capacity} guests</span>
        <div className="house-card-footer">
          <span className="muted">per night</span>
          <strong>
            {house.basePrice} {house.currency}
          </strong>
        </div>
      </div>
    </Link>
  );
}

export default function Catalog() {
  const [page, setPage] = useState(1);
  const [result, setResult] = useState(null);
  const [error, setError] = useState(null);

  useEffect(() => {
    api(`/api/houses?page=${page}&pageSize=${PAGE_SIZE}`)
      .then(setResult)
      .catch((err) => setError(err.message));
  }, [page]);

  if (error) {
    return <div className="alert error">{error}</div>;
  }

  if (!result) {
    return <div className="spinner">Loading houses…</div>;
  }

  const { items, totalPages } = result;

  return (
    <div className="page">
      <div>
        <h1 className="page-title">Houses</h1>
        <p className="page-subtitle">
          Browse the catalog and open a house to see details and prices for your dates.
        </p>
      </div>

      {items.length === 0 ? (
        <div className="empty-state">
          <p>No houses have been listed yet. Owners can add the first one.</p>
        </div>
      ) : (
        <div className="card-grid">
          {items.map((house) => (
            <HouseCard key={house.id} house={house} />
          ))}
        </div>
      )}

      {totalPages > 1 && (
        <div className="row" style={{ justifyContent: 'center' }}>
          <button
            className="btn secondary"
            disabled={page <= 1}
            onClick={() => setPage((current) => current - 1)}
          >
            ← Previous
          </button>
          <span className="muted">
            Page {page} of {totalPages}
          </span>
          <button
            className="btn secondary"
            disabled={page >= totalPages}
            onClick={() => setPage((current) => current + 1)}
          >
            Next →
          </button>
        </div>
      )}
    </div>
  );
}
