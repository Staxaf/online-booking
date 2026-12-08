import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { api } from '../api.js';

// Public house details: everything a guest needs to know before booking —
// description, location, capacity, the base price, who lists the house and
// the photo gallery of the property.

export default function HouseDetail() {
  const { id } = useParams();
  const [house, setHouse] = useState(null);
  const [images, setImages] = useState([]);
  const [error, setError] = useState(null);

  useEffect(() => {
    setHouse(null);
    setError(null);
    api(`/api/houses/${id}`)
      .then(setHouse)
      .then(() => api(`/api/houses/${id}/images`))
      .then(setImages)
      .catch((err) => setError(err.message));
  }, [id]);

  if (error) {
    return (
      <div className="page">
        <div className="card">
          <h1 className="page-title">House not found</h1>
          <p className="muted">{error}</p>
          <Link className="btn secondary" to="/">
            ← Back to the catalog
          </Link>
        </div>
      </div>
    );
  }

  if (!house) {
    return <div className="spinner">Loading house…</div>;
  }

  return (
    <div className="page">
      {house.primaryImageUrl ? (
        <img className="detail-hero" src={house.primaryImageUrl} alt={house.name} />
      ) : (
        <div className="detail-hero-placeholder">🏡</div>
      )}

      <div className="spread">
        <div>
          <h1 className="page-title">{house.name}</h1>
          <p className="page-subtitle">{house.location}</p>
        </div>
        <div className="row">
          <span className="badge price" style={{ fontSize: 14, padding: '6px 12px' }}>
            {house.basePrice} {house.currency} / night
          </span>
          <span className="badge guest">Up to {house.capacity} guests</span>
        </div>
      </div>

      <div className="card-grid">
        <div className="card">
          <h2 className="card-title">About this house</h2>
          <p style={{ whiteSpace: 'pre-line' }}>{house.description}</p>
        </div>

        <div className="card">
          <h2 className="card-title">Hosted by</h2>
          <dl className="definition-list">
            <dt>Owner</dt>
            <dd>{house.owner?.name}</dd>
            <dt>Listed since</dt>
            <dd>{new Date(house.createdAt).toLocaleDateString()}</dd>
          </dl>
          <p className="muted" style={{ marginTop: 12 }}>
            Owners confirm bookings and manage pricing — the booking flow itself arrives
            with the next sprint.
          </p>
        </div>
      </div>

      {images.length > 0 && (
        <div className="card">
          <h2 className="card-title">Photos ({images.length})</h2>
          <div className="gallery">
            {images.map((image) => (
              <div key={image.id} className="photo-tile">
                <img src={image.url} alt={image.fileName} />
                {image.isPrimary && (
                  <span className="badge primary-photo primary-flag">Cover</span>
                )}
              </div>
            ))}
          </div>
        </div>
      )}

      <Link className="btn secondary" to="/">
        ← Back to the catalog
      </Link>
    </div>
  );
}
