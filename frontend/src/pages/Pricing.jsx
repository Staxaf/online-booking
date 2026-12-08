import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { api } from '../api.js';

// Owner pricing screen of one house: the base rate per night (edited through
// the house form) and the special-date rates that override the base price
// for date ranges (holidays, weekends, seasonal prices).

export default function Pricing() {
  const { id } = useParams();
  const navigate = useNavigate();

  const [house, setHouse] = useState(null);
  const [prices, setPrices] = useState(null);
  const [error, setError] = useState(null);
  const [fieldErrors, setFieldErrors] = useState({});
  const [busy, setBusy] = useState(false);

  const [startDate, setStartDate] = useState('');
  const [endDate, setEndDate] = useState('');
  const [price, setPrice] = useState('');

  useEffect(() => {
    api(`/api/houses/${id}`).then(setHouse).catch((err) => setError(err.message));
    api(`/api/houses/${id}/special-prices`)
      .then(setPrices)
      .catch((err) => setError(err.message));
  }, [id]);

  async function addPrice(event) {
    event.preventDefault();
    setError(null);
    setFieldErrors({});
    setBusy(true);
    try {
      await api(`/api/houses/${id}/special-prices`, {
        method: 'POST',
        body: { startDate, endDate, price: Number(price) },
      });
      setStartDate('');
      setEndDate('');
      setPrice('');
      setPrices(await api(`/api/houses/${id}/special-prices`));
    } catch (err) {
      setError(err.message);
      setFieldErrors(err.errors ?? {});
    } finally {
      setBusy(false);
    }
  }

  async function remove(specialPrice) {
    if (
      !window.confirm(
        `Remove the special price for ${specialPrice.startDate} – ${specialPrice.endDate}?`,
      )
    ) {
      return;
    }
    setError(null);
    try {
      await api(`/api/houses/${id}/special-prices/${specialPrice.id}`, { method: 'DELETE' });
      setPrices((current) => current.filter((item) => item.id !== specialPrice.id));
    } catch (err) {
      setError(err.message);
    }
  }

  if (!house || !prices) {
    return <div className="spinner">Loading pricing…</div>;
  }

  const fieldError = (field) => fieldErrors[field]?.[0];
  const nights = (from, to) =>
    Math.round(
      (new Date(to).getTime() - new Date(from).getTime()) / (1000 * 60 * 60 * 24),
    ) + 1;

  return (
    <div className="page">
      <div className="spread">
        <div>
          <h1 className="page-title">Pricing — {house.name}</h1>
          <p className="page-subtitle">
            Base rate and special-date rates that override it for selected periods.
          </p>
        </div>
        <Link className="btn secondary" to="/my-houses">
          ← My houses
        </Link>
      </div>

      {error && <div className="alert error">{error}</div>}

      <div className="card">
        <div className="spread">
          <div>
            <h2 className="card-title">Base price</h2>
            <p className="muted" style={{ margin: 0 }}>
              Applied to every night without a special rate.
            </p>
          </div>
          <div className="row">
            <span className="badge price" style={{ fontSize: 15, padding: '6px 12px' }}>
              {house.basePrice} {house.currency} / night
            </span>
            <button
              className="btn secondary small"
              onClick={() => navigate(`/my-houses/${id}/edit`)}
            >
              Edit
            </button>
          </div>
        </div>
      </div>

      <div className="card">
        <h2 className="card-title">Special prices</h2>
        <form className="form" onSubmit={addPrice}>
          <div className="form-row">
            <div className="field">
              <label htmlFor="startDate">From (inclusive)</label>
              <input
                id="startDate"
                type="date"
                value={startDate}
                onChange={(e) => setStartDate(e.target.value)}
                required
              />
              {fieldError('startDate') && (
                <span className="error">{fieldError('startDate')}</span>
              )}
            </div>

            <div className="field">
              <label htmlFor="endDate">To (inclusive)</label>
              <input
                id="endDate"
                type="date"
                value={endDate}
                onChange={(e) => setEndDate(e.target.value)}
                required
              />
              {fieldError('endDate') && <span className="error">{fieldError('endDate')}</span>}
            </div>
          </div>

          <div className="field">
            <label htmlFor="price">Price per night ({house.currency})</label>
            <input
              id="price"
              type="number"
              min={0.01}
              step={0.01}
              value={price}
              onChange={(e) => setPrice(e.target.value)}
              placeholder="120.00"
              required
            />
            {fieldError('price') && <span className="error">{fieldError('price')}</span>}
          </div>

          <div className="form-actions">
            <button className="btn" type="submit" disabled={busy}>
              {busy ? 'Adding…' : 'Add special price'}
            </button>
          </div>
        </form>

        {prices.length > 0 && (
          <div className="table-wrap" style={{ marginTop: 8 }}>
            <table className="data">
              <thead>
                <tr>
                  <th>Period</th>
                  <th>Nights</th>
                  <th>Price</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                {prices.map((special) => (
                  <tr key={special.id}>
                    <td>
                      {special.startDate} → {special.endDate}
                    </td>
                    <td>{nights(special.startDate, special.endDate)}</td>
                    <td>
                      <strong>
                        {special.price} {special.currency}
                      </strong>{' '}
                      <span className="muted">/ night</span>
                    </td>
                    <td>
                      <button className="btn ghost small" onClick={() => remove(special)}>
                        Remove
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {prices.length === 0 && (
          <p className="muted">
            No special prices yet — add one to override the base rate for a period
            (for example holidays or high season).
          </p>
        )}
      </div>
    </div>
  );
}
