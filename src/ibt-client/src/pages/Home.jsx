import { useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api } from '../api'
import { useApp } from '../store'
import MovieCard, { AgeBadge, Poster, RateButtons, Row, Skeletons } from '../components/MovieCard'

function Hero({ m, personal, user }) {
  const { openFilm } = useApp()
  const kicker = personal ? 'Your top pick' : user.age < 18 ? 'Popular with children your age' : 'Popular right now'
  return (
    <section className="hero">
      {m.backdrop ? <div className="bg" style={{ backgroundImage: `url(${m.backdrop})` }} />
        : m.poster && <div className="bg blur" style={{ backgroundImage: `url(${m.poster})` }} />}
      <div className="wrap">
        <Poster m={m} onClick={() => openFilm(m.id)} />
        <div className="info">
          <span className="kicker">{kicker}</span>
          <h1>{m.title}</h1>
          <div className="facts">
            <span>{m.year}</span><AgeBadge label={m.age_label} />
            {m.match != null && <span className="match">{m.match}% match</span>}
            <span>{m.genres.join(', ')}</span>
          </div>
          {m.reason && <p style={{ fontSize: '1.1rem' }}>{m.reason}{m.shared?.length ? `: both have ${m.shared.join(', ')}.` : '.'}</p>}
          {!m.reason && m.overview && <p className="muted" style={{ maxWidth: '60ch' }}>{m.overview}</p>}
          <div className="actions">
            <div style={{ width: 200 }} className="big"><RateButtons m={m} /></div>
            <button className="btn ghost" onClick={() => openFilm(m.id)}>Why this film?</button>
          </div>
        </div>
      </div>
    </section>
  )
}

export default function Home() {
  const { user, version, say } = useApp()
  const [data, setData] = useState(null)
  const [genres, setGenres] = useState([])
  const [allGenres, setAllGenres] = useState([])
  const [err, setErr] = useState('')

  useEffect(() => { api('/api/genres').then(setAllGenres).catch(() => {}) }, [])
  useEffect(() => {
    let live = true
    api(`/api/recommendations?genres=${encodeURIComponent(genres.join(','))}`)
      .then(d => { if (live) { setData(d); setErr('') } })
      .catch(e => { if (live) { setErr(e.message); say(e.message, true) } })
    return () => { live = false }
  }, [version, genres, say])

  const toggle = g => setGenres(gs => gs.includes(g) ? gs.filter(x => x !== g) : [...gs, g])
  if (err && !data) return <div className="wrap page"><div className="error-banner">{err}</div></div>
  if (!data) return <div className="wrap page"><Skeletons n={12} /></div>

  const [top, ...rest] = data.items
  return (
    <>
      {top && <Hero m={top} personal={data.personal} user={user} />}
      <div className="wrap page" style={{ paddingTop: 28 }}>
        {!data.personal && (
          <div className="note" style={{ marginBottom: 28, display: 'flex', gap: 16, alignItems: 'center', flexWrap: 'wrap', justifyContent: 'space-between' }}>
            <span>These are starting suggestions. Like a few films and this page becomes personal.</span>
            <Link to="/discover" className="btn primary small">Rate some films</Link>
          </div>
        )}
        <section>
          <div className="page-head" style={{ marginBottom: 16 }}>
            <h2>{data.personal ? 'More top picks for you' : 'More suggestions'}</h2>
            <details>
              <summary className="btn ghost small" style={{ listStyle: 'none' }}>Filter by genre{genres.length ? ` (${genres.length})` : ''}</summary>
              <div className="chips" style={{ marginTop: 12, maxWidth: 640 }}>
                {allGenres.map(g => <button key={g} className={`chip ${genres.includes(g) ? 'on' : ''}`} onClick={() => toggle(g)}>{g}</button>)}
              </div>
            </details>
          </div>
          {data.note && <p className="muted" style={{ marginBottom: 12 }}>{data.note}</p>}
          {data.items.length === 0 && <p className="muted">No suitable films found. Try other genres.</p>}
          <div className="grid">{rest.map(m => <MovieCard key={m.id} m={m} />)}</div>
        </section>
        {data.rows.map(r => <Row key={r.title} title={r.title} items={r.items} />)}
        <p className="muted small" style={{ marginTop: 40 }}>
          Curious how this list was made? <Link to="/how">See what happened in the backend</Link>.
        </p>
      </div>
    </>
  )
}
