import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { api } from '../api.js';

// Create and edit form of a house (the same fields for both cases).
// Editing loads the current values through the public house details endpoint
// and sends only the changed fields; the API keeps omitted values as-is.

const EMPTY = {
  name: '',
  description: '',
  location: '',
  capacity: 2,
  basePrice: '',
  currency: 'USD',
};

export default function HouseForm() {
  const { id } = useParams(); // present => edit an existing house
  const navigate = useNavigate();

  const [form, setForm] = useState(EMPTY);
  const [fieldErrors, setFieldErrors] = useState({});
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const [loaded, setLoaded] = useState(!id);

  useEffect(() => {
    if (!id) {
      return;
    }
    api(`/api/houses/${id}`)
      .then((house) => {
        setForm({
          name: house.name,
          description: house.description,
          location: house.location,
          capacity: house.capacity,
          basePrice: house.basePrice,
          currency: house.currency,
        });
        setLoaded(true);
      })
      .catch((err) => setError(err.message));
  }, [id]);

  function set(field, value) {
    setForm((current) => ({ ...current, [field]: value }));
  }

  const fieldError = (field) => fieldErrors[field]?.[0];

  async function onSubmit(event) {
    event.preventDefault();
    setError(null);
    setFieldErrors({});
    setBusy(true);

    const payload = {
      name: form.name,
      description: form.description,
      location: form.location,
      capacity: Number(form.capacity),
      basePrice: Number(form.basePrice),
      currency: form.currency,
    };

    try {
      if (id) {
        await api(`/api/houses/${id}`, { method: 'PUT', body: payload });
      } else {
        await api('/api/houses', { method: 'POST', body: payload });
      }
      navigate('/my-houses', { replace: true });
    } catch (err) {
      setError(err.message);
      setFieldErrors(err.errors ?? {});
    } finally {
      setBusy(false);
    }
  }

  if (!loaded) {
    return <div className="spinner">Loading…</div>;
  }

  return (
    <div className="page">
      <div className="card">
        <h1 className="page-title">{id ? 'Edit house' : 'New house'}</h1>
        <p className="page-subtitle">
          Basic information and the base price per night. Special dates and photos are
          managed on the house screens after creation.
        </p>

        {error && <div className="alert error">{error}</div>}

        <form className="form wide" onSubmit={onSubmit}>
          <div className="field">
            <label htmlFor="name">Name</label>
            <input
              id="name"
              value={form.name}
              onChange={(e) => set('name', e.target.value)}
              placeholder="Sunny Lakeside Cabin"
              required
            />
            {fieldError('name') && <span className="error">{fieldError('name')}</span>}
          </div>

          <div className="field">
            <label htmlFor="description">Description</label>
            <textarea
              id="description"
              rows={4}
              value={form.description}
              onChange={(e) => set('description', e.target.value)}
              placeholder="What makes the house special: rooms, view, sauna…"
              required
            />
            {fieldError('description') && (
              <span className="error">{fieldError('description')}</span>
            )}
          </div>

          <div className="field">
            <label htmlFor="location">Location</label>
            <input
              id="location"
              value={form.location}
              onChange={(e) => set('location', e.target.value)}
              placeholder="Lake View Road 12, Carpathians"
              required
            />
            {fieldError('location') && <span className="error">{fieldError('location')}</span>}
          </div>

          <div className="form-row">
            <div className="field">
              <label htmlFor="capacity">Capacity (guests)</label>
              <input
                id="capacity"
                type="number"
                min={1}
                max={50}
                value={form.capacity}
                onChange={(e) => set('capacity', e.target.value)}
                required
              />
              {fieldError('capacity') && (
                <span className="error">{fieldError('capacity')}</span>
              )}
            </div>

            <div className="field">
              <label htmlFor="basePrice">Base price per night</label>
              <input
                id="basePrice"
                type="number"
                min={0.01}
                step={0.01}
                value={form.basePrice}
                onChange={(e) => set('basePrice', e.target.value)}
                placeholder="95.50"
                required
              />
              {fieldError('basePrice') && (
                <span className="error">{fieldError('basePrice')}</span>
              )}
            </div>
          </div>

          <div className="field">
            <label htmlFor="currency">Currency</label>
            <select
              id="currency"
              value={form.currency}
              onChange={(e) => set('currency', e.target.value)}
            >
              <option value="USD">USD — US dollar</option>
              <option value="EUR">EUR — euro</option>
              <option value="UAH">UAH — hryvnia</option>
            </select>
            {fieldError('currency') && (
              <span className="error">{fieldError('currency')}</span>
            )}
          </div>

          <div className="form-actions">
            <button className="btn" type="submit" disabled={busy}>
              {busy ? 'Saving…' : id ? 'Save changes' : 'Create house'}
            </button>
            <Link className="btn secondary" to="/my-houses">
              Cancel
            </Link>
          </div>
        </form>
      </div>
    </div>
  );
}
