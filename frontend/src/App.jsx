import { Routes, Route, Navigate } from 'react-router-dom';
import Layout from './components/Layout.jsx';
import RequireOwner from './components/RequireOwner.jsx';
import Catalog from './pages/Catalog.jsx';
import HouseDetail from './pages/HouseDetail.jsx';
import Login from './pages/Login.jsx';
import Register from './pages/Register.jsx';
import OwnerHouses from './pages/OwnerHouses.jsx';
import HouseForm from './pages/HouseForm.jsx';
import Pricing from './pages/Pricing.jsx';
import Photos from './pages/Photos.jsx';

export default function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route path="/" element={<Catalog />} />
        <Route path="/houses/:id" element={<HouseDetail />} />
        <Route path="/login" element={<Login />} />
        <Route path="/register" element={<Register />} />

        {/* Owner screens: managing the owner's own houses. */}
        <Route
          path="/my-houses"
          element={
            <RequireOwner>
              <OwnerHouses />
            </RequireOwner>
          }
        />
        <Route
          path="/my-houses/new"
          element={
            <RequireOwner>
              <HouseForm />
            </RequireOwner>
          }
        />
        <Route
          path="/my-houses/:id/edit"
          element={
            <RequireOwner>
              <HouseForm />
            </RequireOwner>
          }
        />
        <Route
          path="/my-houses/:id/pricing"
          element={
            <RequireOwner>
              <Pricing />
            </RequireOwner>
          }
        />
        <Route
          path="/my-houses/:id/photos"
          element={
            <RequireOwner>
              <Photos />
            </RequireOwner>
          }
        />

        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  );
}
