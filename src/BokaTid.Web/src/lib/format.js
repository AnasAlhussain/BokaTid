// API:t skickar tider i UTC. Visning sker alltid i svensk tid.
const TIME_ZONE = 'Europe/Stockholm'

/** Tolkar en tid från API:t som UTC, även om "Z" saknas i strängen. */
export function toDate(value) {
  if (value instanceof Date) return value
  const hasZone = /([zZ]|[+-]\d{2}:\d{2})$/.test(value)
  return new Date(hasZone ? value : `${value}Z`)
}

export const formatTime = (value) =>
  toDate(value).toLocaleTimeString('sv-SE', { hour: '2-digit', minute: '2-digit', timeZone: TIME_ZONE })

export const formatDay = (value) =>
  toDate(value).toLocaleDateString('sv-SE', { weekday: 'long', day: 'numeric', month: 'long', timeZone: TIME_ZONE })

export const formatShortDay = (value) =>
  toDate(value).toLocaleDateString('sv-SE', { weekday: 'short', day: 'numeric', month: 'short', timeZone: TIME_ZONE })

export const formatPrice = (amount) =>
  new Intl.NumberFormat('sv-SE', { style: 'currency', currency: 'SEK', maximumFractionDigits: 0 }).format(amount)

/** yyyy-MM-dd för ett datum, i svensk tid. Används som ?date= mot API:t. */
export const toIsoDate = (date) => date.toLocaleDateString('sv-SE', { timeZone: TIME_ZONE })

export function upcomingDays(count) {
  const days = []
  const start = new Date()
  for (let i = 0; i < count; i++) {
    const day = new Date(start)
    day.setDate(start.getDate() + i)
    days.push(day)
  }
  return days
}

export const statusLabels = {
  Booked: 'Bokad',
  Cancelled: 'Avbokad',
  Completed: 'Genomförd',
}

export const roleLabels = {
  SuperAdmin: 'Superadmin',
  Admin: 'Admin',
  Employee: 'Personal',
  Customer: 'Kund',
}

export const isStaff = (role) => ['SuperAdmin', 'Admin', 'Employee'].includes(role)

/** Startsida beroende på roll. */
export const homeFor = (role) => (isStaff(role) ? '/personal' : '/boka')

/** Kunder kan avboka själva senast så här många timmar innan. Backend avgör alltid. */
export const CUSTOMER_CANCEL_LIMIT_HOURS = 24

export const hoursUntil = (value) => (toDate(value).getTime() - Date.now()) / 36e5
