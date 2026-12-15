import { Navigate, useLocation } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { homeFor } from '../lib/format'

/**
 * Skyddar en sida i frontend. Det här är bara för användarvänlighet –
 * den riktiga kontrollen sker i backend på varje API-anrop.
 */
export default function RequireRole({ roles, children }) {
  const { user } = useAuth()
  const location = useLocation()

  if (!user) return <Navigate to="/login" replace state={{ from: location.pathname }} />
  if (roles && !roles.includes(user.role)) return <Navigate to={homeFor(user.role)} replace />

  return children
}
