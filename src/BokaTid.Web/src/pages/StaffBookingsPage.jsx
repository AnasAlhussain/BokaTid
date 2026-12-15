import { useCallback, useEffect, useMemo, useState } from 'react'
import { api } from '../api/client'
import { ErrorMessage, Loading, StatusBadge, SuccessMessage } from '../components/Feedback'
import { formatDay, formatPrice, formatTime, statusLabels, toDate, toIsoDate } from '../lib/format'

/** Personalvy: alla bokningar, filtrerade på dag, status och person i personalen. */
export default function StaffBookingsPage() {
  const [date, setDate] = useState(() => toIsoDate(new Date()))
  const [status, setStatus] = useState('')
  const [employeeId, setEmployeeId] = useState('')

  const [bookings, setBookings] = useState(null)
  const [error, setError] = useState(null)
  const [message, setMessage] = useState(null)
  const [busyId, setBusyId] = useState(null)
  const [confirmingId, setConfirmingId] = useState(null)

  const load = useCallback(() => {
    setError(null)
    setBookings(null)
    api
      .bookings({ date, status })
      .then(setBookings)
      .catch((err) => setError(err.message))
  }, [date, status])

  useEffect(load, [load])

  const employees = useMemo(() => {
    const map = new Map()
    bookings?.forEach((b) => map.set(b.employeeId, b.employeeName))
    return [...map.entries()].sort((a, b) => a[1].localeCompare(b[1], 'sv'))
  }, [bookings])

  const visible = (bookings ?? []).filter((b) => !employeeId || b.employeeId === employeeId)
  const activeCount = visible.filter((b) => b.status === 'Booked').length

  const runAction = async (booking, action, doneText) => {
    setError(null)
    setMessage(null)
    setBusyId(booking.id)
    try {
      await action(booking.id)
      setMessage(`${doneText}: ${booking.customerName}, ${formatTime(booking.startTime)}.`)
      setConfirmingId(null)
      load()
    } catch (err) {
      setError(err.message)
    } finally {
      setBusyId(null)
    }
  }

  const shiftDay = (days) => {
    const current = new Date(`${date || toIsoDate(new Date())}T12:00:00`)
    current.setDate(current.getDate() + days)
    setDate(toIsoDate(current))
  }

  return (
    <div className="staff">
      <h1>Bokningar</h1>

      <div className="filters" role="search">
        <div className="field field-inline">
          <span id="date-label">Dag</span>
          <div className="date-control">
            <button type="button" className="button button-quiet" aria-label="Föregående dag" onClick={() => shiftDay(-1)} disabled={!date}>
              ‹
            </button>
            <input type="date" aria-labelledby="date-label" value={date} onChange={(e) => setDate(e.target.value)} />
            <button type="button" className="button button-quiet" aria-label="Nästa dag" onClick={() => shiftDay(1)} disabled={!date}>
              ›
            </button>
          </div>
        </div>

        <label className="field field-inline">
          <span>Status</span>
          <select value={status} onChange={(e) => setStatus(e.target.value)}>
            <option value="">Alla</option>
            <option value="Booked">Bokad</option>
            <option value="Completed">Genomförd</option>
            <option value="Cancelled">Avbokad</option>
          </select>
        </label>

        <label className="field field-inline">
          <span>Personal</span>
          <select value={employeeId} onChange={(e) => setEmployeeId(e.target.value)}>
            <option value="">Alla</option>
            {employees.map(([id, name]) => (
              <option key={id} value={id}>
                {name}
              </option>
            ))}
          </select>
        </label>

        <button type="button" className="button button-quiet" onClick={() => setDate('')} disabled={!date}>
          Visa alla dagar
        </button>
      </div>

      <ErrorMessage>{error}</ErrorMessage>
      <SuccessMessage>{message}</SuccessMessage>

      {!bookings ? (
        !error && <Loading />
      ) : (
        <>
          <p className="day-summary">
            {date ? formatDay(`${date}T12:00:00Z`) : 'Alla dagar'}: {visible.length} bokningar, varav {activeCount} aktiva
          </p>

          {visible.length === 0 ? (
            <p className="empty">Inga bokningar matchar filtret.</p>
          ) : (
            <div className="table-wrap">
              <table className="table">
                <thead>
                  <tr>
                    <th scope="col">Tid</th>
                    <th scope="col">Kund</th>
                    <th scope="col">Behandling</th>
                    <th scope="col">Personal</th>
                    <th scope="col">Status</th>
                    <th scope="col">
                      <span className="visually-hidden">Åtgärder</span>
                    </th>
                  </tr>
                </thead>
                <tbody>
                  {visible.map((b) => {
                    const started = toDate(b.startTime).getTime() <= Date.now()
                    return (
                      <tr key={b.id}>
                        <td className="cell-time">
                          <strong>
                            {formatTime(b.startTime)}–{formatTime(b.endTime)}
                          </strong>
                          {!date && <span className="muted small">{formatDay(b.startTime)}</span>}
                        </td>
                        <td>
                          <strong>{b.customerName}</strong>
                          {b.customerPhone && <span className="muted small">{b.customerPhone}</span>}
                          {b.note && <span className="muted small">”{b.note}”</span>}
                        </td>
                        <td>
                          {b.serviceName}
                          <span className="muted small">{formatPrice(b.price)}</span>
                        </td>
                        <td>{b.employeeName}</td>
                        <td>
                          <StatusBadge status={b.status} label={statusLabels[b.status]} />
                        </td>
                        <td className="cell-actions">
                          {b.status === 'Booked' && (
                            <>
                              {started && (
                                <button
                                  type="button"
                                  className="button"
                                  disabled={busyId === b.id}
                                  onClick={() => runAction(b, api.completeBooking, 'Genomförd')}
                                >
                                  Markera genomförd
                                </button>
                              )}
                              {confirmingId === b.id ? (
                                <>
                                  <button
                                    type="button"
                                    className="button button-danger"
                                    disabled={busyId === b.id}
                                    onClick={() => runAction(b, api.cancelBooking, 'Avbokad')}
                                  >
                                    Ja, avboka
                                  </button>
                                  <button type="button" className="button button-quiet" onClick={() => setConfirmingId(null)}>
                                    Nej
                                  </button>
                                </>
                              ) : (
                                <button type="button" className="button button-quiet" onClick={() => setConfirmingId(b.id)}>
                                  Avboka
                                </button>
                              )}
                            </>
                          )}
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}
    </div>
  )
}
