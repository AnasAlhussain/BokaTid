// Liten fetch-wrapper: lägger på JWT, tolkar ProblemDetails från API:t och
// ger tydliga felmeddelanden. All behörighet kontrolleras ändå i backend.

const BASE_URL = import.meta.env.VITE_API_URL ?? ''

let accessToken = null
let onUnauthorized = null

export function setAccessToken(token) {
  accessToken = token
}

export function setUnauthorizedHandler(handler) {
  onUnauthorized = handler
}

export class ApiError extends Error {
  constructor(status, message) {
    super(message)
    this.status = status
  }
}

const defaultMessages = {
  400: 'Uppgifterna kunde inte sparas. Kontrollera fälten.',
  401: 'Du behöver logga in igen.',
  403: 'Du har inte behörighet att göra det här.',
  404: 'Det du letar efter finns inte.',
  409: 'Någon hann före. Ladda om och försök igen.',
  429: 'För många försök. Vänta en minut och försök igen.',
}

function messageFrom(status, data) {
  if (data?.errors && typeof data.errors === 'object') {
    const first = Object.values(data.errors).flat()[0]
    if (first) return first
  }
  return data?.detail || defaultMessages[status] || 'Något gick fel på servern. Försök igen.'
}

export async function request(path, { method = 'GET', body } = {}) {
  const headers = { Accept: 'application/json' }
  if (body !== undefined) headers['Content-Type'] = 'application/json'
  if (accessToken) headers.Authorization = `Bearer ${accessToken}`

  let response
  try {
    response = await fetch(BASE_URL + path, {
      method,
      headers,
      body: body !== undefined ? JSON.stringify(body) : undefined,
    })
  } catch {
    throw new ApiError(0, 'Kunde inte nå servern. Kontrollera att API:t är igång.')
  }

  if (response.status === 204) return null

  const text = await response.text()
  let data = null
  if (text) {
    try {
      data = JSON.parse(text)
    } catch {
      data = null
    }
  }

  if (!response.ok) {
    // Token har gått ut eller kontot har spärrats: logga ut i appen.
    if (response.status === 401 && accessToken && onUnauthorized) onUnauthorized()
    throw new ApiError(response.status, messageFrom(response.status, data))
  }

  return data
}

function query(params) {
  const search = new URLSearchParams()
  Object.entries(params).forEach(([key, value]) => {
    if (value !== undefined && value !== null && value !== '') search.set(key, value)
  })
  const text = search.toString()
  return text ? `?${text}` : ''
}

export const api = {
  login: (email, password) => request('/api/auth/login', { method: 'POST', body: { email, password } }),
  me: () => request('/api/auth/me'),

  services: () => request('/api/services'),
  timeSlots: (params) => request(`/api/timeslots${query(params)}`),

  bookings: (params = {}) => request(`/api/bookings${query(params)}`),
  createBooking: (timeSlotId, serviceId, note) =>
    request('/api/bookings', { method: 'POST', body: { timeSlotId, serviceId, note: note || null } }),
  cancelBooking: (id) => request(`/api/bookings/${id}/cancel`, { method: 'POST' }),
  completeBooking: (id) => request(`/api/bookings/${id}/complete`, { method: 'POST' }),
}
