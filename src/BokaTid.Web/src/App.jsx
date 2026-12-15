import { Navigate, Route, Routes } from 'react-router-dom'
import { useAuth } from './auth/AuthContext'
import Layout from './components/Layout'
import RequireRole from './components/RequireRole'
import { homeFor } from './lib/format'
import LoginPage from './pages/LoginPage'
import BookPage from './pages/BookPage'
import MyBookingsPage from './pages/MyBookingsPage'
import StaffBookingsPage from './pages/StaffBookingsPage'

const STAFF = ['SuperAdmin', 'Admin', 'Employee']

function Home() {
  const { user } = useAuth()
  return <Navigate to={user ? homeFor(user.role) : '/login'} replace />
}

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route
        element={
          <RequireRole>
            <Layout />
          </RequireRole>
        }
      >
        <Route path="/boka" element={<RequireRole roles={['Customer']}><BookPage /></RequireRole>} />
        <Route path="/mina-bokningar" element={<RequireRole roles={['Customer']}><MyBookingsPage /></RequireRole>} />
        <Route path="/personal" element={<RequireRole roles={STAFF}><StaffBookingsPage /></RequireRole>} />
      </Route>
      <Route path="*" element={<Home />} />
    </Routes>
  )
}
