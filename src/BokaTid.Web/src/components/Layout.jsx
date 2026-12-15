import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { isStaff, roleLabels } from '../lib/format'

export default function Layout() {
  const { user, logout } = useAuth()
  const navigate = useNavigate()

  const handleLogout = () => {
    logout()
    navigate('/login')
  }

  return (
    <div className="app">
      <header className="topbar">
        <div className="topbar-inner">
          <span className="wordmark" aria-label="BokaTid">
            Boka<span className="wordmark-tid">Tid</span>
          </span>

          {/* Menyn visar bara det rollen har nytta av. Backend kontrollerar ändå varje anrop. */}
          <nav className="nav" aria-label="Huvudmeny">
            {user.role === 'Customer' && (
              <>
                <NavLink to="/boka">Boka tid</NavLink>
                <NavLink to="/mina-bokningar">Mina bokningar</NavLink>
              </>
            )}
            {isStaff(user.role) && <NavLink to="/personal">Bokningar</NavLink>}
          </nav>

          <div className="account">
            <span className="account-name">
              {user.firstName} {user.lastName}
              <span className="role-tag">{roleLabels[user.role] ?? user.role}</span>
            </span>
            <button type="button" className="button button-quiet" onClick={handleLogout}>
              Logga ut
            </button>
          </div>
        </div>
      </header>

      <main className="page">
        <Outlet />
      </main>
    </div>
  )
}
