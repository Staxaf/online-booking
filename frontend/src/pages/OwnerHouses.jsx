import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api.js';
import { useAuth } from '../auth.jsx';

// The owner's own houses: a list with the base data and entry points for
// editing and deleting. Deletion is blocked by the API while a house has
// active bookings (Sprint 2 feature) — the error is surfaced here.

export default function OwnerHouses() {
  const { user } = useAuth();
  const [houses, setHouses] = useState(null);
  const [error, setError] = useState(null);

  useEffect(() => {
    api('/api/houses/mine')
      .then(setHouses)
      .catch((err) => setError(err.message));
  }, []);

  async function remove(house) {
    if (!window.confirm(`Delete “${house.name}”? This cannot be undone.`)) {
      return;
    }
    setError(null);
    try {
      await api(`/api/houses/${house.id}`, { method: 'DELETE' });
      setHouses((current) => current.filter((item) => item.id !== house.id));
    } catch (err) {
      setError(err.message);
    }
  }

  if (error && !houses) {
    return (
      <div className="page">
        <div className="alert error">{error}</div>
      </div>
    );
  }

  if (!houses) {
    return <div className="spinner">Loading…</div>;
  }

  return (
    <div className="page">
      <div className="spread">
        <div>
          <h1 className="page-title">My houses</h1>
          <p className="page-subtitle">Houses listed by {user?.name}.</p>
        </div>
        <Link className="btn" to="/my-houses/new">
          + Add house
        </Link>
      </div>

      {error && <div className="alert error">{error}</div>}

      {houses.length === 0 ? (
        <div className="empty-state">
          <p>You have not listed any houses yet.</p>
          <Link className="btn" to="/my-houses/new">
            Create the first one
          </Link>
        </div>
      ) : (
        <div className="table-wrap card">
          <table className="data">
            <thead>
              <tr>
                <th>Name</th>
                <th>Location</th>
                <th>Capacity</th>
                <th>Base price</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              {houses.map((house) => (
                <tr key={house.id}>
                  <td>
                    <strong>{house.name}</strong>
                  </td>
                  <td className="muted">{house.location}</td>
                  <td>{house.capacity} guests</td>
                  <td>
                    {house.basePrice} {house.currency} / night
                  </td>
                  <td>
                    <div className="row">
                      <Link className="btn secondary small" to={`/my-houses/${house.id}/edit`}>
                        Edit
                      </Link>
                      <Link className="btn secondary small" to={`/my-houses/${house.id}/pricing`}>
                        Pricing
                      </Link>
                      <Link className="btn secondary small" to={`/my-houses/${house.id}/photos`}>
                        Photos
                      </Link>
                      <button className="btn ghost small" onClick={() => remove(house)}>
                        Delete
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
