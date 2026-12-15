export function ErrorMessage({ children }) {
  if (!children) return null
  return (
    <p className="notice notice-error" role="alert">
      {children}
    </p>
  )
}

export function SuccessMessage({ children }) {
  if (!children) return null
  return (
    <p className="notice notice-success" role="status">
      {children}
    </p>
  )
}

export function Loading({ children = 'Hämtar…' }) {
  return (
    <p className="loading" role="status">
      {children}
    </p>
  )
}

export function StatusBadge({ status, label }) {
  return <span className={`status status-${status.toLowerCase()}`}>{label}</span>
}
