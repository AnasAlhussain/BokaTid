import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import { ErrorMessage, Loading, StatusBadge, SuccessMessage } from '../components/Feedback'
import {
  CUSTOMER_CANCEL_LIMIT_HOURS,
  formatDay,
  formatPrice,
  formatTime,
  hoursUntil,
  statusLabels,
  toDate,
} from '../lib/format'

export default function MyBookingsPage() {
  const [bookings, setBookings] = useState(null)
  const [error, setError] = useState(null)
  const [message, setMessage] = useState(null)
  const [confirmingId, setConfirmingId] = useState(null)
  const [busyId, setBusyId] = useState(null)

  const load = useCallback(() => {
    // API:t returnerar bara den inloggade kundens egna bokningar.
    api.bookings().then(setBookings).catch((err) => setError(err.message))
  }, [])

  useEffect(load, [load])

  const handleCancel = async (booking) => {
    setError(null)
    setMessage(null)
    setBusyId(booking.id)
    try {
      await api.cancelBooking(booking.id)
      setMessage(`Avbokad: ${booking.serviceName} ${formatDay(booking.startTime)} kl. ${formatTime(booking.startTime)}.`)
      setConfirmingId(null)
      load()
    } catch (err) {
      setError(err.message)
    } finally {
      setBusyId(null)
    }
  }

  if (!bookings) {
    return (
      <>
        <h1>Mina bokningar</h1>
        <ErrorMessage>{error}</ErrorMessage>
        {!error && <Loading />}
      </>
    )
  }

  const now = Date.now()
  const upcoming = bookings.filter((b) => b.status === 'Booked' && toDate(b.startTime).getTime() > now)
  const history = bookings
    .filter((b) => !upcoming.includes(b))
    .sort((a, b) => toDate(b.startTime) - toDate(a.startTime))

  return (
    <div className="my-bookings">
      <h1>Mina bokningar</h1>
      <ErrorMessage>{error}</ErrorMessage>
      <SuccessMessage>{message}</SuccessMessage>

      <section aria-labelledby="upcoming-heading">
        <h2 id="upcoming-heading">Kommande</h2>
        {upcoming.length === 0 ? (
          <p className="empty">
            Du har inga kommande tider. <Link to="/boka">Boka en tid</Link>
          </p>
        ) : (
          <ul className="booking-list">
            {upcoming.map((booking) => {
              const tooLate = hoursUntil(booking.startTime) < CUSTOMER_CANCEL_LIMIT_HOURS
              return (
                <li key={booking.id} className="booking">
                  <div className="booking-when">
                    <span className="booking-time">{formatTime(booking.startTime)}</span>
                    <span className="booking-day">{formatDay(booking.startTime)}</span>
                  </div>
                  <div className="booking-what">
                    <strong>{booking.serviceName}</strong>
                    <span>
                      hos {booking.employeeName}, {formatPrice(booking.price)}
                    </span>
                    {booking.note && <span className="muted">”{booking.note}”</span>}
                  </div>
                  <div className="booking-actions">
                    {tooLate ? (
                      <p className="muted small">
                        Mindre än {CUSTOMER_CANCEL_LIMIT_HOURS} timmar kvar. Ring salongen för att avboka.
                      </p>
                    ) : confirmingId === booking.id ? (
                      <>
                        <button
                          type="button"
                          className="button button-danger"
                          disabled={busyId === booking.id}
                          onClick={() => handleCancel(booking)}
                        >
                          {busyId === booking.id ? 'Avbokar…' : 'Ja, avboka'}
                        </button>
                        <button type="button" className="button button-quiet" onClick={() => setConfirmingId(null)}>
                          Behåll tiden
                        </button>
                      </>
                    ) : (
                      <button type="button" className="button" onClick={() => setConfirmingId(booking.id)}>
                        Avboka
                      </button>
                    )}
                  </div>
                </li>
              )
            })}
          </ul>
        )}
      </section>

      {history.length > 0 && (
        <section aria-labelledby="history-heading">
          <h2 id="history-heading">Tidigare och avbokade</h2>
          <ul className="booking-list booking-list-quiet">
            {history.map((booking) => (
              <li key={booking.id} className="booking">
                <div className="booking-when">
                  <span className="booking-time">{formatTime(booking.startTime)}</span>
                  <span className="booking-day">{formatDay(booking.startTime)}</span>
                </div>
                <div className="booking-what">
                  <strong>{booking.serviceName}</strong>
                  <span>hos {booking.employeeName}</span>
                </div>
                <div className="booking-actions">
                  <StatusBadge status={booking.status} label={statusLabels[booking.status]} />
                </div>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}
