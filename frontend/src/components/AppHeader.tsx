import { Link, NavLink } from 'react-router-dom';

export function AppHeader() {
  return (
    <header className="app-header">
      <div className="app-header__inner">
        <Link to="/" className="brand" aria-label="Ana sayfaya dön">
          <span className="brand__mark" aria-hidden="true">
            <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round">
              <path d="M5 6h14M5 12h14M5 18h8" />
              <path d="M17 15l2.5 2.5L24 13" transform="translate(-4 0)" />
            </svg>
          </span>
          <span className="brand__text">
            <strong>Veri Aktarım</strong>
            <small>Müşteri kayıt merkezi</small>
          </span>
        </Link>

        <nav className="app-nav" aria-label="Ana gezinme">
          <NavLink to="/" end className={({ isActive }) => (isActive ? 'nav-link is-active' : 'nav-link')}>
            İçe aktarmalar
          </NavLink>
        </nav>
      </div>
    </header>
  );
}
