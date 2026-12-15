import { useState } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { ErrorMessage } from '../components/Feedback'
import { homeFor } from '../lib/format'

// Påhittade testkonton från seed-datan. Visas bara i utvecklingsläge.
const testAccounts = [
  { email: 'klara.kund@example.com', label: 'Klara (kund)' },
  { email: 'kalle.kund@example.com', label: 'Kalle (kund)' },
  { email: 'erik.anstalld@example.com', label: 'Erik (personal)' },
  { email: 'admin@example.com', label: 'Alva (admin)' },
]

export default function LoginPage() {
  const { user, login, sessionEndedMessage } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState(null)
  const [submitting, setSubmitting] = useState(false)

  if (user) return <Navigate to={homeFor(user.role)} replace />

  const handleSubmit = async (event) => {
    event.preventDefault()
    setError(null)
    setSubmitting(true)
    try {
      const loggedIn = await login(email.trim(), password)
      navigate(location.state?.from ?? homeFor(loggedIn.role), { replace: true })
    } catch (err) {
      setError(err.message)
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="login">
      <section className="login-intro">
        <span className="wordmark wordmark-large">
          Boka<span className="wordmark-tid">Tid</span>
        </span>
        <p className="login-lead">Välj behandling, hitta en ledig tid och boka direkt – utan att ringa.</p>
      </section>

      <section className="login-panel" aria-labelledby="login-heading">
        <h1 id="login-heading">Logga in</h1>
        {sessionEndedMessage && <p className="notice">{sessionEndedMessage}</p>}

        <form onSubmit={handleSubmit} className="form" noValidate>
          <label className="field">
            <span>E-post</span>
            <input
              type="email"
              autoComplete="username"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              required
            />
          </label>
          <label className="field">
            <span>Lösenord</span>
            <input
              type="password"
              autoComplete="current-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
            />
          </label>

          <ErrorMessage>{error}</ErrorMessage>

          <button type="submit" className="button button-primary button-wide" disabled={submitting || !email || !password}>
            {submitting ? 'Loggar in…' : 'Logga in'}
          </button>
        </form>

        {import.meta.env.DEV && (
          <div className="dev-accounts">
            <p>Testkonton (endast utveckling) – fyll i e-post och skriv lösenordet från User Secrets:</p>
            <div className="dev-accounts-list">
              {testAccounts.map((account) => (
                <button key={account.email} type="button" className="chip" onClick={() => setEmail(account.email)}>
                  {account.label}
                </button>
              ))}
            </div>
          </div>
        )}
      </section>
    </div>
  )
}
