import { useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api/client'
import { ErrorMessage, Loading } from '../components/Feedback'
import { formatDay, formatPrice, formatShortDay, formatTime, toDate, toIsoDate, upcomingDays } from '../lib/format'

const DAYS_AHEAD = 14

const minutesBetween = (start, end) => (toDate(end) - toDate(start)) / 60000

export default function BookPage() {
  const days = useMemo(() => upcomingDays(DAYS_AHEAD), [])

  const [services, setServices] = useState(null)
  const [serviceId, setServiceId] = useState(null)
  const [day, setDay] = useState(days[0])
  const [slots, setSlots] = useState(null)
  const [slotId, setSlotId] = useState(null)
  const [note, setNote] = useState('')

  const [error, setError] = useState(null)
  const [submitting, setSubmitting] = useState(false)
  const [confirmation, setConfirmation] = useState(null)
  const [reloadKey, setReloadKey] = useState(0)

  useEffect(() => {
    api.services().then(setServices).catch((err) => setError(err.message))
  }, [])

  useEffect(() => {
    let cancelled = false
    setSlots(null)
    setSlotId(null)
    api
      .timeSlots({ date: toIsoDate(day) })
      .then((result) => !cancelled && setSlots(result))
      .catch((err) => !cancelled && setError(err.message))
    return () => {
      cancelled = true
    }
  }, [day, reloadKey])

  const service = services?.find((s) => s.id === serviceId) ?? null

  // Visa bara tider som räcker för den valda tjänsten, grupperade per person i personalen.
  const slotsByEmployee = useMemo(() => {
    if (!slots || !service) return []
    const groups = new Map()
    slots
      .filter((slot) => !slot.isBooked && minutesBetween(slot.startTime, slot.endTime) >= service.durationMinutes)
      .forEach((slot) => {
        if (!groups.has(slot.employeeId)) groups.set(slot.employeeId, { name: slot.employeeName, slots: [] })
        groups.get(slot.employeeId).slots.push(slot)
      })
    return [...groups.values()].sort((a, b) => a.name.localeCompare(b.name, 'sv'))
  }, [slots, service])

  const slot = slots?.find((s) => s.id === slotId) ?? null

  const handleBook = async () => {
    setError(null)
    setSubmitting(true)
    try {
      const booking = await api.createBooking(slot.id, service.id, note.trim())
      setConfirmation(booking)
      setSlotId(null)
      setNote('')
      setReloadKey((k) => k + 1)
    } catch (err) {
      setError(err.message)
      if (err.status === 409) setReloadKey((k) => k + 1) // tiden togs av någon annan – hämta lediga tider igen
    } finally {
      setSubmitting(false)
    }
  }

  if (confirmation) {
    return (
      <section className="confirmation" aria-live="polite">
        <h1>Din tid är bokad</h1>
        <p className="confirmation-when">
          {formatDay(confirmation.startTime)}, {formatTime(confirmation.startTime)}–{formatTime(confirmation.endTime)}
        </p>
        <p>
          {confirmation.serviceName} hos {confirmation.employeeName} · {formatPrice(confirmation.price)}
        </p>
        <p className="muted">Du kan avboka själv fram till 24 timmar innan.</p>
        <div className="actions">
          <Link to="/mina-bokningar" className="button button-primary">
            Visa mina bokningar
          </Link>
          <button type="button" className="button button-quiet" onClick={() => setConfirmation(null)}>
            Boka en tid till
          </button>
        </div>
      </section>
    )
  }

  return (
    <div className="book">
      <h1>Boka tid</h1>
      <ErrorMessage>{error}</ErrorMessage>

      <section className="step" aria-labelledby="step-service">
        <h2 id="step-service">
          <span className="step-number">1</span>Välj behandling
        </h2>
        {!services ? (
          <Loading />
        ) : (
          <div className="service-list" role="radiogroup" aria-labelledby="step-service">
            {services.map((s) => (
              <label key={s.id} className={`service ${s.id === serviceId ? 'is-selected' : ''}`}>
                <input
                  type="radio"
                  name="service"
                  value={s.id}
                  checked={s.id === serviceId}
                  onChange={() => {
                    setServiceId(s.id)
                    setSlotId(null)
                  }}
                />
                <span className="service-name">{s.name}</span>
                <span className="service-meta">
                  {s.durationMinutes} min · {formatPrice(s.price)}
                </span>
                {s.description && <span className="service-description">{s.description}</span>}
              </label>
            ))}
          </div>
        )}
      </section>

      <section className="step" aria-labelledby="step-time" aria-disabled={!service}>
        <h2 id="step-time">
          <span className="step-number">2</span>Välj dag och tid
        </h2>

        <div className="day-strip" role="tablist" aria-label="Dag">
          {days.map((d) => {
            const selected = toIsoDate(d) === toIsoDate(day)
            return (
              <button
                key={toIsoDate(d)}
                type="button"
                role="tab"
                aria-selected={selected}
                className={`day ${selected ? 'is-selected' : ''}`}
                onClick={() => setDay(d)}
              >
                {formatShortDay(d)}
              </button>
            )
          })}
        </div>

        {!service ? (
          <p className="muted">Välj en behandling först, så visas tiderna som räcker för den.</p>
        ) : !slots ? (
          <Loading>Hämtar lediga tider…</Loading>
        ) : slotsByEmployee.length === 0 ? (
          <p className="empty">Inga lediga tider {formatDay(day)}. Prova en annan dag.</p>
        ) : (
          <div className="schedule">
            {slotsByEmployee.map((group) => (
              <div key={group.name} className="schedule-column">
                <h3>{group.name}</h3>
                <div className="time-grid">
                  {group.slots.map((s) => (
                    <button
                      key={s.id}
                      type="button"
                      className={`time ${s.id === slotId ? 'is-selected' : ''}`}
                      aria-pressed={s.id === slotId}
                      onClick={() => setSlotId(s.id)}
                    >
                      {formatTime(s.startTime)}
                    </button>
                  ))}
                </div>
              </div>
            ))}
          </div>
        )}
      </section>

      <section className="step" aria-labelledby="step-confirm">
        <h2 id="step-confirm">
          <span className="step-number">3</span>Bekräfta
        </h2>
        {service && slot ? (
          <div className="summary">
            <p className="summary-when">
              {formatDay(slot.startTime)}, {formatTime(slot.startTime)}
            </p>
            <p>
              {service.name} hos {slot.employeeName} · {service.durationMinutes} min · {formatPrice(service.price)}
            </p>
            <label className="field">
              <span>Meddelande till salongen (valfritt)</span>
              <textarea value={note} maxLength={500} rows={2} onChange={(e) => setNote(e.target.value)} />
            </label>
            <button type="button" className="button button-primary" onClick={handleBook} disabled={submitting}>
              {submitting ? 'Bokar…' : 'Boka tid'}
            </button>
          </div>
        ) : (
          <p className="muted">När du har valt behandling och tid visas en sammanfattning här.</p>
        )}
      </section>
    </div>
  )
}
