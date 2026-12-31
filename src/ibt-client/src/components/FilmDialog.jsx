import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api } from '../api'
import { useApp } from '../store'
import MovieCard, { AgeBadge, Poster, RateButtons } from './MovieCard'

function ScoreLine({ label, value, max = 1 }) {
  const pct = Math.max(0, Math.min(100, (value / max) * 100))
  return (
    <div className="score-line">
      <span>{label}</span>
      <div className="track" style={{ height: 12, background: 'var(--ink-3)', borderRadius: 6, position: 'relative', overflow: 'hidden', minWidth: 0 }}>
        <div className="fill" style={{ position: 'absolute', top: 0, bottom: 0, left: 0, width: `${pct}%`, background: 'var(--g)', borderRadius: 6 }} />
      </div>
      <b>{value.toFixed(3)}</b>
    </div>
  )
}

// Details of one film: why it was recommended, the scores behind it, and "more like this".
export default function FilmDialog() {
  const { openId, openFilm, version, say } = useApp()
  const [film, setFilm] = useState(null)
  const nav = useNavigate()
  const closeRef = useRef()

  useEffect(() => {
    if (!openId) { setFilm(null); return }
    let live = true
    api(`/api/movies/${openId}`).then(f => live && setFilm(f)).catch(e => { say(e.message, true); openFilm(null) })
    return () => { live = false }
  }, [openId, version, say, openFilm])

  useEffect(() => {
    if (!openId) return
    const onKey = e => e.key === 'Escape' && openFilm(null)
    document.addEventListener('keydown', onKey)
    document.body.style.overflow = 'hidden'
    closeRef.current?.focus()
    return () => { document.removeEventListener('keydown', onKey); document.body.style.overflow = '' }
  }, [openId, openFilm])

  if (!openId) return null
  return (
    <div className="backdrop" onClick={e => e.target === e.currentTarget && openFilm(null)}>
      <div className="dialog" role="dialog" aria-modal="true" aria-label={film?.title || 'Film details'}>
        {!film ? <div style={{ padding: 40 }} className="muted">Loading…</div> : <>
          <div className="top">
            <button className="close" ref={closeRef} onClick={() => openFilm(null)} aria-label="Close">✕</button>
            <Poster m={film} onClick={() => {}} />
            <div style={{ display: 'grid', gap: 14, alignContent: 'start' }}>
              <h1 style={{ fontSize: 'clamp(1.6rem, 3vw, 2.4rem)', paddingRight: 40 }}>{film.title}</h1>
              <div style={{ display: 'flex', gap: 10, alignItems: 'center', flexWrap: 'wrap' }} className="muted">
                <span>{film.year}</span><AgeBadge label={film.age_label} /><span>{film.genres.join(', ')}</span>
              </div>
              {film.overview && <p style={{ maxWidth: '62ch' }}>{film.overview}</p>}
              <div style={{ maxWidth: 260 }} className="big"><RateButtons m={film} /></div>
              <button className="btn ghost small" style={{ justifySelf: 'start' }}
                      onClick={() => { openFilm(null); nav(`/how?compare=${film.id}#compare`) }}>
                See what changes if I like or dislike it
              </button>
            </div>
          </div>
          <div className="body">
            {film.why && (
              <section className="panel why">
                <h3>Why this film is recommended</h3>
                {film.why.because && <p>Because you liked <b>{film.why.because}</b>
                  {film.why.shared.length > 0 && <> — it shares {film.why.shared.join(', ')}</>}.</p>}
                {(() => { const mx = Math.max(film.why.collaborative, film.why.content, film.why.score, 1e-9); return <>
                  <ScoreLine label="Collaborative (RP3β)" value={film.why.collaborative} max={mx} />
                  <ScoreLine label="Content (genres, title, decade)" value={film.why.content} max={mx} />
                  <ScoreLine label="Final score" value={film.why.score} max={mx} />
                </> })()}
                <p className="muted small">Final score = 0.5 × collaborative + 0.5 × content + a small popularity term,
                  before the adjustments and the age filter.</p>
              </section>
            )}
            {film.my_rating && <p className="muted">You rated this film, so it is not recommended to you again.</p>}
            {film.more_like_this.length > 0 && (
              <section>
                <h2 style={{ marginBottom: 14 }}>More like this</h2>
                <div className="scroller">{film.more_like_this.map(m => <MovieCard key={m.id} m={m} showReason={false} />)}</div>
              </section>
            )}
          </div>
        </>}
      </div>
    </div>
  )
}
