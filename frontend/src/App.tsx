import { Link, Route, Routes } from 'react-router-dom';
import { AppHeader } from './components/AppHeader';
import { ImportDetailPage } from './pages/ImportDetailPage';
import { ImportsPage } from './pages/ImportsPage';

export function App() {
  return (
    <div className="app-shell">
      <AppHeader />
      <main className="app-main">
        <Routes>
          <Route path="/" element={<ImportsPage />} />
          <Route path="/imports/:id" element={<ImportDetailPage />} />
          <Route
            path="*"
            element={
              <div className="page">
                <div className="empty-state">
                  <strong>Sayfa bulunamadı</strong>
                  <span className="muted">
                    Aradığınız sayfa mevcut değil. <Link to="/">İçe aktarmalara dön</Link>
                  </span>
                </div>
              </div>
            }
          />
        </Routes>
      </main>
      <footer className="app-footer">
        <span>Müşteri Veri Aktarım Sistemi</span>
      </footer>
    </div>
  );
}
