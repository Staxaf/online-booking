import { useEffect, useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { api } from '../api.js';

// Owner photo screen of one house: uploading new photos (multipart/form-data),
// browsing the gallery and promoting a photo to the primary (cover) image or
// deleting it. The first photo of a house becomes the cover automatically.

export default function Photos() {
  const { id } = useParams();

  const [house, setHouse] = useState(null);
  const [images, setImages] = useState(null);
  const [error, setError] = useState(null);
  const [busy, setBusy] = useState(false);
  const fileInput = useRef(null);

  useEffect(() => {
    api(`/api/houses/${id}`).then(setHouse).catch((err) => setError(err.message));
    api(`/api/houses/${id}/images`)
      .then(setImages)
      .catch((err) => setError(err.message));
  }, [id]);

  async function refresh() {
    setImages(await api(`/api/houses/${id}/images`));
  }

  async function upload(event) {
    event.preventDefault();
    const file = fileInput.current?.files?.[0];
    setError(null);
    if (!file) {
      setError('Choose an image file first.');
      return;
    }

    setBusy(true);
    try {
      const formData = new FormData();
      formData.append('file', file);
      await api(`/api/houses/${id}/images`, { method: 'POST', formData });
      fileInput.current.value = '';
      await refresh();
    } catch (err) {
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  async function setPrimary(image) {
    setError(null);
    try {
      await api(`/api/houses/${id}/images/${image.id}/primary`, { method: 'POST' });
      await refresh();
    } catch (err) {
      setError(err.message);
    }
  }

  async function remove(image) {
    if (!window.confirm(`Delete “${image.fileName}”?`)) {
      return;
    }
    setError(null);
    try {
      await api(`/api/houses/${id}/images/${image.id}`, { method: 'DELETE' });
      await refresh();
    } catch (err) {
      setError(err.message);
    }
  }

  if (!house || !images) {
    return <div className="spinner">Loading photos…</div>;
  }

  return (
    <div className="page">
      <div className="spread">
        <div>
          <h1 className="page-title">Photos — {house.name}</h1>
          <p className="page-subtitle">
            Upload JPG, PNG or WebP images up to 5 MB. The first photo becomes the cover;
            promote another one any time.
          </p>
        </div>
        <Link className="btn secondary" to="/my-houses">
          ← My houses
        </Link>
      </div>

      {error && <div className="alert error">{error}</div>}

      <div className="card">
        <h2 className="card-title">Add a photo</h2>
        <form className="form" onSubmit={upload}>
          <div className="field">
            <label htmlFor="file">Image file</label>
            <input
              id="file"
              ref={fileInput}
              type="file"
              accept="image/jpeg,image/png,image/webp"
            />
          </div>
          <div className="form-actions">
            <button className="btn" type="submit" disabled={busy}>
              {busy ? 'Uploading…' : 'Upload'}
            </button>
          </div>
        </form>
      </div>

      <div className="card">
        <h2 className="card-title">Gallery ({images.length})</h2>
        {images.length === 0 ? (
          <p className="muted">
            No photos yet — the house shows the placeholder icon in the catalog until
            you upload the first one.
          </p>
        ) : (
          <div className="gallery">
            {images.map((image) => (
              <div key={image.id} className="photo-tile">
                <img src={image.url} alt={image.fileName} />
                {image.isPrimary && (
                  <span className="badge primary-photo primary-flag">Cover</span>
                )}
                <div className="photo-tile-actions">
                  {!image.isPrimary && (
                    <button className="btn secondary small" onClick={() => setPrimary(image)}>
                      Make cover
                    </button>
                  )}
                  <button className="btn ghost small" onClick={() => remove(image)}>
                    Delete
                  </button>
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
