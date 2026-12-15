import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import { api, setAccessToken, setUnauthorizedHandler } from '../api/client'

const AuthContext = createContext(null)

/**
 * Håller inloggad användare och token.
 * Token sparas bara i minnet (inte i localStorage), så den kan inte läsas av
 * skript som körs senare och försvinner när fliken stängs eller laddas om.
 */
export function AuthProvider({ children }) {
  const [user, setUser] = useState(null)
  const [sessionEndedMessage, setSessionEndedMessage] = useState(null)

  const logout = useCallback((message = null) => {
    setAccessToken(null)
    setUser(null)
    setSessionEndedMessage(message)
  }, [])

  useEffect(() => {
    setUnauthorizedHandler(() => logout('Du har blivit utloggad. Logga in igen.'))
    return () => setUnauthorizedHandler(null)
  }, [logout])

  const login = useCallback(async (email, password) => {
    const response = await api.login(email, password)
    setAccessToken(response.token)
    setUser(response.user)
    setSessionEndedMessage(null)
    return response.user
  }, [])

  const value = useMemo(
    () => ({ user, login, logout, sessionEndedMessage }),
    [user, login, logout, sessionEndedMessage],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth() {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth måste användas inuti AuthProvider')
  return context
}
